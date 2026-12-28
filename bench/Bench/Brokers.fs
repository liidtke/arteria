/// Starting, stopping and locating the brokers under test.
module Bench.Brokers

open System
open System.Diagnostics
open System.IO
open System.Text.RegularExpressions
open System.Threading.Tasks
open Bench.Util

type Kind =
  /// sync = "group": confirm after fsync.
  | Arteria
  /// sync = "interval" (the default): confirm once written, fsync every 100 ms, like RabbitMQ classic queues.
  | ArteriaInterval
  /// Three nodes on this machine (docs/cluster.md) with sync = "interval", in one cgroup.
  /// Clients spread over the nodes, so most publishes and deliveries take a forwarding hop.
  | ArteriaCluster
  | RabbitClassic

  member k.IsArteriaBroker = (k <> RabbitClassic)

  /// The broker's `sync` setting.
  member k.Sync = if k = Arteria then "group" else "interval"

  member k.Name =
    match k with
    | Arteria -> "arteria"
    | ArteriaInterval -> "arteria-interval"
    | ArteriaCluster -> "arteria-cluster"
    | RabbitClassic -> "rabbitmq-classic"

type Settings =
  { /// The prebuilt broker binary.
    binary: string
    /// Root of every data directory this run creates (on /home, never tmpfs).
    dataRoot: string
    /// bench/ in the repository, for rabbitmq/90-bench.conf.
    benchDir: string
    /// Where results go (default bench/results).
    results: string }

let ArteriaPort = 25680
let RabbitPort = 25672
let RabbitImage = "docker.io/library/rabbitmq:management"
let RabbitContainer = "arteria-bench-rabbit"
let RabbitVolume = "arteria-bench-rabbit-data"
let Token = "secret"
let TokenSha = "2bb80d537b1da3e38bd30361aa855686bde0eacd7162fef6a25fe97bf527a25b"

/// The cluster's nodes and their client ports; node a listens on ArteriaPort.
let ClusterNodes = [ "a"; "b"; "c" ]
let clusterPort (i: int) = ArteriaPort + i
let ClusterToken = "bench-cluster"

/// The client port for the `i`th client connection of a broker: on a cluster, one node after
/// another.
let clientPort (kind: Kind) (i: int) =
  if kind = ArteriaCluster then clusterPort (i % ClusterNodes.Length) else ArteriaPort

type Running =
  { kind: Kind
    /// cgroup v2 path (under /sys/fs/cgroup) that holds every broker process.
    cgroup: string
    pid: int
    port: int
    /// Host path of the broker's data, for du.
    dataPath: string
    /// Wall time from launch to the first accepted TCP connection (on a cluster, on every node).
    startupMs: float
    /// The process systemd-run started: the broker, or on a cluster the shell around its nodes.
    proc: Process option }

let private cgroupOf (pid: int) =
  File.ReadAllText($"/proc/{pid}/cgroup").Trim().Split('\n')
  |> Array.pick (fun l -> if l.StartsWith "0::" then Some(l.Substring 3) else None)

// ---- Arteria ----

let arteriaDataDir (s: Settings) = Path.Combine(s.dataRoot, "arteria")

let private writeArteriaConfig (s: Settings) (dataDir: string) (port: int) (sync: string) =
  let path = Path.Combine(s.dataRoot, $"arteria-{port}.toml")

  File.WriteAllText(
    path,
    $"""# Written by bench/. Defaults for everything else (max_inflight = 256 and so on).
listen = "127.0.0.1:{port}"
admin_listen = ""
data_dir = "{dataDir}"
sync = "{sync}"

[[token]]
name = "bench"
sha256 = "{TokenSha}"
publish = ["*"]
consume = ["*"]
declare = true
"""
  )

  path

let clusterDataDir (s: Settings) = Path.Combine(s.dataRoot, "arteria-cluster")

let private sha256Hex (text: string) =
  Convert.ToHexStringLower(Security.Cryptography.SHA256.HashData(Text.Encoding.UTF8.GetBytes text))

/// Node `i`'s config: the bench token, the peer token, the cluster list, no admin listener.
let private writeClusterConfig (s: Settings) (i: int) =
  let id = ClusterNodes[i]
  let path = Path.Combine(s.dataRoot, $"arteria-cluster-{id}.toml")

  let nodes =
    ClusterNodes
    |> List.mapi (fun k n -> $"[[cluster.nodes]]\nid = \"{n}\"\naddr = \"127.0.0.1:{clusterPort k}\"\n")
    |> String.concat "\n"

  File.WriteAllText(
    path,
    $"""# Written by bench/: node {id} of a three-node cluster.
listen = "127.0.0.1:{clusterPort i}"
admin_listen = ""
data_dir = "{Path.Combine(clusterDataDir s, id)}"
sync = "interval"

[[token]]
name = "bench"
sha256 = "{TokenSha}"
publish = ["*"]
consume = ["*"]
declare = true

[[token]]
name = "cluster"
sha256 = "{sha256Hex ClusterToken}"
peer = true

[cluster]
node = "{id}"

{nodes}"""
  )

  path

/// The broker processes in `cgroup`.
let private brokerPids (cgroup: string) =
  File.ReadAllLines($"/sys/fs/cgroup{cgroup}/cgroup.procs")
  |> Array.map int
  |> Array.filter (fun pid ->
    try
      File.ReadAllText($"/proc/{pid}/comm").Trim() = "arteria"
    with _ ->
      false)

/// Starts the three nodes in one systemd scope, so the sampler sees all of them, and waits until
/// every node accepts connections and its peer links had time to come up.
let private startCluster (s: Settings) =
  task {
    let dataDir = clusterDataDir s
    Directory.CreateDirectory dataDir |> ignore
    let configs = [ for i in 0 .. ClusterNodes.Length - 1 -> writeClusterConfig s i ]
    let unit = $"arteria-bench-{unixMs ()}"

    let nodes =
      configs
      |> List.mapi (fun i c ->
        let logPath = Path.Combine(s.dataRoot, "arteria-cluster-" + ClusterNodes[i] + ".log")
        $"'{s.binary}' serve '{c}' >>'{logPath}' 2>&1 &")
      |> String.concat " "

    let psi =
      ProcessStartInfo(
        "/bin/sh",
        [ "-c"
          $"export ARTERIA_CLUSTER_TOKEN='{ClusterToken}'; exec systemd-run --user --scope --quiet --unit={unit} -- /bin/sh -c \"{nodes} wait\"" ]
      )

    let t0 = Stopwatch.GetTimestamp()
    let p = Process.Start psi
    let mutable ms = 0.0

    for i in 0 .. ClusterNodes.Length - 1 do
      let! m = waitForPort (clusterPort i) t0 (TimeSpan.FromSeconds 30.0)
      ms <- m

    let cgroup = cgroupOf p.Id
    let pids = brokerPids cgroup

    if pids.Length <> ClusterNodes.Length then
      failwithf "expected %d arteria processes in %s, found %d" ClusterNodes.Length cgroup pids.Length

    // Links connect with a backoff from 100 ms; give them time so the first scenario does not
    // measure fallbacks.
    do! Task.Delay 1000

    return
      { kind = ArteriaCluster
        cgroup = cgroup
        pid = p.Id
        port = ArteriaPort
        dataPath = dataDir
        startupMs = ms
        proc = Some p }
  }

/// Starts the broker in its own systemd scope, so it has a cgroup like the container does.
/// systemd-run --scope execs the command in place: the pid is the broker's.
let private startSingle (s: Settings) (kind: Kind) =

  task {
    let dataDir = arteriaDataDir s
    Directory.CreateDirectory dataDir |> ignore
    let config = writeArteriaConfig s dataDir ArteriaPort kind.Sync
    let logPath = Path.Combine(s.dataRoot, "arteria.log")
    let unit = $"arteria-bench-{unixMs ()}"

    let psi =
      ProcessStartInfo(
        "/bin/sh",
        [ "-c"
          $"exec systemd-run --user --scope --quiet --unit={unit} -- '{s.binary}' serve '{config}' >>'{logPath}' 2>&1" ]
      )

    let t0 = Stopwatch.GetTimestamp()
    let p = Process.Start psi
    let! ms = waitForPort ArteriaPort t0 (TimeSpan.FromSeconds 30.0)
    let comm = File.ReadAllText($"/proc/{p.Id}/comm").Trim()

    if comm <> "arteria" then
      failwithf "expected pid %d to be arteria, it is %s" p.Id comm

    return
      { kind = kind
        cgroup = cgroupOf p.Id
        pid = p.Id
        port = ArteriaPort
        dataPath = dataDir
        startupMs = ms
        proc = Some p }
  }

/// Starts the broker, or every node of the cluster.
let startArteria (s: Settings) (kind: Kind) =
  if kind = ArteriaCluster then startCluster s else startSingle s kind

/// SIGTERM and wait; returns the milliseconds the broker (every node of a cluster) took to exit.
let stopArteria (r: Running) =
  task {
    let t0 = Stopwatch.GetTimestamp()
    let pids = if r.kind = ArteriaCluster then brokerPids r.cgroup else [| r.pid |]

    for pid in pids do
      kill (pid, SIGTERM) |> ignore

    do! r.proc.Value.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds 60.0)
    return elapsedMs t0
  }

/// Startup time of the bare binary (no systemd-run), started `n` times on a fresh data
/// directory each time.
let measureArteriaStartup (s: Settings) (n: int) (withData: string option) =
  task {
    let results = ResizeArray()

    for i in 1..n do
      let dataDir =
        match withData with
        | Some d -> d
        | None -> Path.Combine(s.dataRoot, $"arteria-startup-{i}")

      Directory.CreateDirectory dataDir |> ignore
      let port = ArteriaPort + 10
      let config = writeArteriaConfig s dataDir port "group"

      let psi =
        ProcessStartInfo(s.binary, [ "serve"; config ], RedirectStandardOutput = true, RedirectStandardError = true)

      let t0 = Stopwatch.GetTimestamp()
      use p = Process.Start psi
      let! ms = waitForPort port t0 (TimeSpan.FromSeconds 60.0)
      let rss = File.ReadAllLines($"/proc/{p.Id}/status") |> Array.find (fun l -> l.StartsWith "VmRSS:")
      kill (p.Id, SIGTERM) |> ignore
      do! p.WaitForExitAsync()
      results.Add(ms, int64 (rss.Split(' ', StringSplitOptions.RemoveEmptyEntries)[1]))

      if withData.IsNone then
        Directory.Delete(dataDir, true)

      File.Delete config

    return List.ofSeq results
  }

// ---- RabbitMQ ----

let private rabbitState () =
  let pid = int (runOk "podman" [ "inspect"; "--format"; "{{.State.Pid}}"; RabbitContainer ])
  let cgroup = runOk "podman" [ "inspect"; "--format"; "{{.State.CgroupPath}}"; RabbitContainer ]
  pid, cgroup

let rabbitDataPath () =
  runOk "podman" [ "volume"; "inspect"; "--format"; "{{.Mountpoint}}"; RabbitVolume ]

/// RabbitMQ's own "Time to start RabbitMQ: N ms" from the latest boot in the log.
let rabbitSelfReportedStartMs () =
  let _, out, err = run "podman" [ "logs"; RabbitContainer ]

  Regex.Matches(out + "\n" + err, @"Time to start RabbitMQ: (\d+) ms")
  |> Seq.tryLast
  |> Option.map (fun m -> float m.Groups[1].Value)
  |> Option.defaultValue nan

let private startRabbitContainer (kind: Kind) =
  task {
    let t0 = Stopwatch.GetTimestamp()
    runOk "podman" [ "start"; RabbitContainer ] |> ignore
    let! ms = waitForPort RabbitPort t0 (TimeSpan.FromSeconds 120.0)
    let pid, cgroup = rabbitState ()

    return
      { kind = kind
        cgroup = cgroup
        pid = pid
        port = RabbitPort
        dataPath = rabbitDataPath ()
        startupMs = ms
        proc = None }
  }

/// Creates the volume and container (host network, ports moved off the defaults) and starts it.
/// The startup time covers `podman start` to the first accepted AMQP connection.
let createAndStartRabbit (s: Settings) (kind: Kind) =
  let conf = Path.Combine(s.dataRoot, "90-bench.conf")
  File.Copy(Path.Combine(s.benchDir, "rabbitmq", "90-bench.conf"), conf, true)
  runOk "podman" [ "volume"; "create"; RabbitVolume ] |> ignore

  runOk
    "podman"
    [ "create"
      "--name"
      RabbitContainer
      "--network"
      "host"
      "-e"
      "RABBITMQ_NODENAME=rabbit@localhost"
      "-e"
      "RABBITMQ_DIST_PORT=25674"
      "-e"
      "ERL_EPMD_PORT=25675"
      "-e"
      "ERL_EPMD_ADDRESS=127.0.0.1"
      "-e"
      "RABBITMQ_SERVER_ADDITIONAL_ERL_ARGS=-kernel inet_dist_use_interface {127,0,0,1}"
      "-v"
      $"{RabbitVolume}:/var/lib/rabbitmq"
      "-v"
      $"{conf}:/etc/rabbitmq/conf.d/90-bench.conf:ro,Z"
      RabbitImage ]
  |> ignore

  startRabbitContainer kind

let restartRabbit (kind: Kind) = startRabbitContainer kind

let stopRabbit () =
  let t0 = Stopwatch.GetTimestamp()
  runOk "podman" [ "stop"; "-t"; "120"; RabbitContainer ] |> ignore
  elapsedMs t0

let removeRabbit () =
  run "podman" [ "rm"; "-f"; RabbitContainer ] |> ignore
  run "podman" [ "volume"; "rm"; "-f"; RabbitVolume ] |> ignore

let rabbitVersion () =
  runOk "podman" [ "exec"; RabbitContainer; "rabbitmqctl"; "version" ]

let rabbitImageSize () =
  int64 (runOk "podman" [ "image"; "inspect"; "--format"; "{{.Size}}"; RabbitImage ])
