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
  /// Three nodes on this machine (docs/cluster.md) with sync = "interval", each in its own
  /// cgroup. Clients spread over the nodes, so most publishes and deliveries take a forwarding hop.
  | ArteriaCluster
  | RabbitClassic
  | Kafka
  /// Three Kafka brokers in one KRaft cluster, each in its own container and cgroup.
  | KafkaCluster

  member k.IsArteriaBroker =
    match k with
    | Arteria
    | ArteriaInterval
    | ArteriaCluster -> true
    | RabbitClassic
    | Kafka
    | KafkaCluster -> false

  member k.IsKafkaBroker = k = Kafka || k = KafkaCluster

  /// The broker's `sync` setting.
  member k.Sync = if k = Arteria then "group" else "interval"

  member k.Name =
    match k with
    | Arteria -> "arteria"
    | ArteriaInterval -> "arteria-interval"
    | ArteriaCluster -> "arteria-cluster"
    | RabbitClassic -> "rabbitmq-classic"
    | Kafka -> "kafka"
    | KafkaCluster -> "kafka-cluster"

type Settings =
  { /// The prebuilt broker binary.
    binary: string
    /// Root of every data directory this run creates (on /home, never tmpfs).
    dataRoot: string
    /// Three roots for cluster nodes, one per node (may be on different drives). With no
    /// `--cluster-drives` all three are `dataRoot`.
    clusterDrives: string list
    /// bench/ in the repository, for rabbitmq/90-bench.conf.
    benchDir: string
    /// Where results go (default bench/results).
    results: string
    /// CPU quota for each broker/node cgroup (`0` = unlimited).
    cpus: int
    /// Memory limit for each broker/node cgroup in MiB (`0` = unlimited).
    memoryMb: int }

let ArteriaPort = 25680
let RabbitPort = 25672
let RabbitImage = "docker.io/library/rabbitmq:management"
let RabbitContainer = "arteria-bench-rabbit"
let RabbitVolume = "arteria-bench-rabbit-data"
let KafkaPort = 25692
let KafkaControllerPort = 25693
let KafkaImage = "docker.io/apache/kafka:4.4.0"
let KafkaContainer = "arteria-bench-kafka"
let KafkaVolume = "arteria-bench-kafka-data"
let KafkaClusterNodes = 3
/// Cluster node i listens for clients on base + 2*i and for the KRaft controller on + 1.
let KafkaClusterBasePort = 25702
let kafkaClusterClientPort (i: int) = KafkaClusterBasePort + 2 * i
let kafkaClusterControllerPort (i: int) = kafkaClusterClientPort i + 1
let kafkaClusterName (i: int) = $"arteria-bench-kafka-{i + 1}"
let KafkaClusterNames = [ for i in 0 .. KafkaClusterNodes - 1 -> kafkaClusterName i ]
/// Partitions per topic. Six matches the six-CPU broker budget and lets four drain
/// consumers (the bench's DrainConsumers) share the work.
let KafkaPartitions = 6
/// Arteria topics use the same six partitions as Kafka, so cluster publishes spread over
/// the nodes instead of all landing on one node per topic.
let ArteriaPartitions = 6us
let Token = "secret"
let TokenSha = "2bb80d537b1da3e38bd30361aa855686bde0eacd7162fef6a25fe97bf527a25b"

/// systemd-run properties that place the same CPU and memory limits on Arteria's cgroup
/// that the containers get from podman.
let private systemdLimitArgs (s: Settings) =
  [ if s.cpus > 0 then
      yield "-p"
      yield sprintf "CPUQuota=%d%%" (s.cpus * 100)
    if s.memoryMb > 0 then
      yield "-p"
      yield $"MemoryMax={s.memoryMb}M" ]

let private containerLimitArgs (s: Settings) =
  [ if s.cpus > 0 then
      yield "--cpus"
      yield string s.cpus
    if s.memoryMb > 0 then
      yield "--memory"
      yield $"{s.memoryMb}m"
      yield "--memory-swap"
      yield $"{s.memoryMb}m" ]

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
    /// Comma-separated cgroup v2 paths (under /sys/fs/cgroup), one per broker/node.
    cgroup: string
    pid: int
    port: int
    /// Host paths of the broker's data, one per node, for du.
    dataPaths: string list
    /// Wall time from launch to the first accepted TCP connection (on a cluster, on every node).
    startupMs: float
    /// The processes systemd-run started (none for containers).
    procs: Process list }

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

/// Node `i`'s data directory: on clusterDrives[i], so nodes can live on different drives.
let arteriaClusterDataDir (s: Settings) (i: int) =
  Path.Combine(s.clusterDrives[i], "arteria-cluster", ClusterNodes[i])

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
data_dir = "{arteriaClusterDataDir s i}"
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

/// The broker processes in `cgroups` (comma-separated cgroup paths).
let private brokerPids (cgroups: string) =
  cgroups.Split(',', StringSplitOptions.RemoveEmptyEntries)
  |> Array.collect (fun cgroup ->
    match File.Exists($"/sys/fs/cgroup{cgroup}/cgroup.procs") with
    | true -> File.ReadAllLines($"/sys/fs/cgroup{cgroup}/cgroup.procs") |> Array.map int
    | false -> [||])
  |> Array.distinct
  |> Array.filter (fun pid ->
    try
      File.ReadAllText($"/proc/{pid}/comm").Trim() = "arteria"
    with _ ->
      false)

/// Starts the three nodes, each in its own systemd scope with its own cgroup limit, and waits
/// until every node accepts connections and its peer links had time to come up.
let private startCluster (s: Settings) =
  task {
    let dataDirs = [ for i in 0 .. ClusterNodes.Length - 1 -> arteriaClusterDataDir s i ]

    for d in dataDirs do
      Directory.CreateDirectory d |> ignore

    let configs = [ for i in 0 .. ClusterNodes.Length - 1 -> writeClusterConfig s i ]
    let limits = systemdLimitArgs s |> String.concat " "
    let baseUnit = $"arteria-bench-{unixMs ()}"

    let t0 = Stopwatch.GetTimestamp()

    let procs =
      configs
      |> List.mapi (fun i c ->
        let logPath = Path.Combine(s.dataRoot, "arteria-cluster-" + ClusterNodes[i] + ".log")
        let unit = $"{baseUnit}-{ClusterNodes[i]}"

        let psi =
          ProcessStartInfo(
            "/bin/sh",
            [ "-c"
              $"export ARTERIA_CLUSTER_TOKEN='{ClusterToken}'; exec systemd-run --user --scope --quiet {limits} --unit={unit} -- '{s.binary}' serve '{c}' >>'{logPath}' 2>&1" ]
          )

        Process.Start psi)

    let mutable ms = 0.0

    for i in 0 .. ClusterNodes.Length - 1 do
      let! m = waitForPort (clusterPort i) t0 (TimeSpan.FromSeconds 30.0)
      ms <- m

    for p in procs do
      let comm = File.ReadAllText($"/proc/{p.Id}/comm").Trim()

      if comm <> "arteria" then
        failwithf "expected pid %d to be arteria, it is %s" p.Id comm

    let cgroup = procs |> List.map (fun p -> cgroupOf p.Id) |> String.concat ","

    if brokerPids cgroup |> Array.length <> ClusterNodes.Length then
      failwithf "expected %d arteria processes in %s" ClusterNodes.Length cgroup

    // Links connect with a backoff from 100 ms; give them time so the first scenario does not
    // measure fallbacks.
    do! Task.Delay 1000

    return
      { kind = ArteriaCluster
        cgroup = cgroup
        pid = procs.Head.Id
        port = ArteriaPort
        dataPaths = dataDirs
        startupMs = ms
        procs = procs }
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

    let limits = systemdLimitArgs s |> String.concat " "

    let psi =
      ProcessStartInfo(
        "/bin/sh",
        [ "-c"
          $"exec systemd-run --user --scope --quiet {limits} --unit={unit} -- '{s.binary}' serve '{config}' >>'{logPath}' 2>&1" ]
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
        dataPaths = [ dataDir ]
        startupMs = ms
        procs = [ p ] }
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

    let waits = r.procs |> List.map (fun p -> p.WaitForExitAsync()) |> Array.ofList
    do! Task.WhenAll(waits).WaitAsync(TimeSpan.FromSeconds 60.0)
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
        dataPaths = [ rabbitDataPath () ]
        startupMs = ms
        procs = [] }
  }

/// Creates the volume and container (host network, ports moved off the defaults) and starts it.
/// The startup time covers `podman start` to the first accepted AMQP connection.
let createAndStartRabbit (s: Settings) (kind: Kind) =
  let conf = Path.Combine(s.dataRoot, "90-bench.conf")
  File.Copy(Path.Combine(s.benchDir, "rabbitmq", "90-bench.conf"), conf, true)
  runOk "podman" [ "volume"; "create"; RabbitVolume ] |> ignore

  runOk
    "podman"
    ([ "create"
       "--name"
       RabbitContainer
       "--network"
       "host" ]
     @ containerLimitArgs s
     @ [ "-e"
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
         RabbitImage ])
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

// ---- Kafka ----

let private kafkaState () =
  let pid = int (runOk "podman" [ "inspect"; "--format"; "{{.State.Pid}}"; KafkaContainer ])
  let cgroup = runOk "podman" [ "inspect"; "--format"; "{{.State.CgroupPath}}"; KafkaContainer ]
  pid, cgroup

let kafkaDataPath () =
  runOk "podman" [ "volume"; "inspect"; "--format"; "{{.Mountpoint}}"; KafkaVolume ]

let private startKafkaContainer (kind: Kind) =
  task {
    let t0 = Stopwatch.GetTimestamp()
    runOk "podman" [ "start"; KafkaContainer ] |> ignore
    let! ms = waitForPort KafkaPort t0 (TimeSpan.FromSeconds 120.0)
    let pid, cgroup = kafkaState ()

    return
      { kind = kind
        cgroup = cgroup
        pid = pid
        port = KafkaPort
        dataPaths = [ kafkaDataPath () ]
        startupMs = ms
        procs = [] }
  }

/// Creates the volume and single-node KRaft Kafka container (host network, ports moved off
/// the defaults) and starts it. Topics are durable and created explicitly by the bench with
/// six partitions; the broker does not fsync per message (log.flush.interval.messages is
/// left at the Kafka default, like RabbitMQ classic queues and arteria-interval).
let createAndStartKafka (s: Settings) (kind: Kind) =
  runOk "podman" [ "volume"; "create"; KafkaVolume ] |> ignore

  let env =
    [ "CLUSTER_ID=4L6g3nShT-eMCtK--X86sw"
      "KAFKA_NODE_ID=1"
      "KAFKA_PROCESS_ROLES=broker,controller"
      $"KAFKA_CONTROLLER_QUORUM_VOTERS=1@127.0.0.1:{KafkaControllerPort}"
      $"KAFKA_LISTENERS=PLAINTEXT://127.0.0.1:{KafkaPort},CONTROLLER://127.0.0.1:{KafkaControllerPort}"
      $"KAFKA_ADVERTISED_LISTENERS=PLAINTEXT://127.0.0.1:{KafkaPort}"
      "KAFKA_CONTROLLER_LISTENER_NAMES=CONTROLLER"
      "KAFKA_INTER_BROKER_LISTENER_NAME=PLAINTEXT"
      "KAFKA_LISTENER_SECURITY_PROTOCOL_MAP=CONTROLLER:PLAINTEXT,PLAINTEXT:PLAINTEXT"
      "KAFKA_LOG_DIRS=/var/lib/kafka/data"
      "KAFKA_AUTO_CREATE_TOPICS_ENABLE=false"
      "KAFKA_GROUP_INITIAL_REBALANCE_DELAY_MS=0"
      "KAFKA_OFFSETS_TOPIC_NUM_PARTITIONS=6"
      "KAFKA_OFFSETS_TOPIC_REPLICATION_FACTOR=1"
      "KAFKA_TRANSACTION_STATE_LOG_NUM_PARTITIONS=6"
      "KAFKA_TRANSACTION_STATE_LOG_REPLICATION_FACTOR=1"
      "KAFKA_TRANSACTION_STATE_LOG_MIN_ISR=1" ]

  let envArgs = env |> List.collect (fun e -> [ "-e"; e ])

  runOk
    "podman"
    ([ "create"
       "--name"
       KafkaContainer
       "--network"
       "host" ]
     @ containerLimitArgs s
     @ envArgs
     @ [ "-v"
         $"{KafkaVolume}:/var/lib/kafka/data"
         KafkaImage ])
  |> ignore

  startKafkaContainer kind

let restartKafka (kind: Kind) = startKafkaContainer kind

let stopKafka () =
  let t0 = Stopwatch.GetTimestamp()
  runOk "podman" [ "stop"; "-t"; "120"; KafkaContainer ] |> ignore
  elapsedMs t0

let removeKafka () =
  run "podman" [ "rm"; "-f"; KafkaContainer ] |> ignore
  run "podman" [ "volume"; "rm"; "-f"; KafkaVolume ] |> ignore

/// The "Kafka version: x.y.z" line from the broker's latest log.
let kafkaVersion () =
  let _, out, err = run "podman" [ "logs"; KafkaContainer ]

  Regex.Matches(out + "\n" + err, @"Kafka version: ([^\s]+)")
  |> Seq.tryLast
  |> Option.map (fun m -> m.Groups[1].Value)
  |> Option.defaultValue "unknown"

let kafkaImageSize () =
  int64 (runOk "podman" [ "image"; "inspect"; "--format"; "{{.Size}}"; KafkaImage ])

// ---- Kafka cluster (three KRaft brokers, one per drive) ----

let kafkaClusterDataDir (s: Settings) (i: int) =
  Path.Combine(s.clusterDrives[i], "kafka-cluster", $"node-{i + 1}")

let kafkaClusterDataDirs (s: Settings) =
  [ for i in 0 .. KafkaClusterNodes - 1 -> kafkaClusterDataDir s i ]

let private kafkaContainerState (name: string) =
  let pid = int (runOk "podman" [ "inspect"; "--format"; "{{.State.Pid}}"; name ])
  let cgroup = runOk "podman" [ "inspect"; "--format"; "{{.State.CgroupPath}}"; name ]
  pid, cgroup

let private kafkaClusterEnv (i: int) =
  let voters =
    [ for k in 0 .. KafkaClusterNodes - 1 -> $"{k + 1}@127.0.0.1:{kafkaClusterControllerPort k}" ]
    |> String.concat ","

  [ "CLUSTER_ID=4L6g3nShT-eMCtK--X86sw"
    $"KAFKA_NODE_ID={i + 1}"
    "KAFKA_PROCESS_ROLES=broker,controller"
    $"KAFKA_CONTROLLER_QUORUM_VOTERS={voters}"
    $"KAFKA_LISTENERS=PLAINTEXT://127.0.0.1:{kafkaClusterClientPort i},CONTROLLER://127.0.0.1:{kafkaClusterControllerPort i}"
    $"KAFKA_ADVERTISED_LISTENERS=PLAINTEXT://127.0.0.1:{kafkaClusterClientPort i}"
    "KAFKA_CONTROLLER_LISTENER_NAMES=CONTROLLER"
    "KAFKA_INTER_BROKER_LISTENER_NAME=PLAINTEXT"
    "KAFKA_LISTENER_SECURITY_PROTOCOL_MAP=CONTROLLER:PLAINTEXT,PLAINTEXT:PLAINTEXT"
    "KAFKA_LOG_DIRS=/var/lib/kafka/data"
    "KAFKA_AUTO_CREATE_TOPICS_ENABLE=false"
    "KAFKA_GROUP_INITIAL_REBALANCE_DELAY_MS=0"
    "KAFKA_OFFSETS_TOPIC_NUM_PARTITIONS=6"
    "KAFKA_OFFSETS_TOPIC_REPLICATION_FACTOR=3"
    "KAFKA_TRANSACTION_STATE_LOG_NUM_PARTITIONS=6"
    "KAFKA_TRANSACTION_STATE_LOG_REPLICATION_FACTOR=3"
    "KAFKA_TRANSACTION_STATE_LOG_MIN_ISR=2"
    "KAFKA_MIN_INSYNC_REPLICAS=1"
    "KAFKA_DEFAULT_REPLICATION_FACTOR=1" ]

let private startKafkaCluster (s: Settings) (kind: Kind) =
  task {
    let t0 = Stopwatch.GetTimestamp()

    for name in KafkaClusterNames do
      runOk "podman" [ "start"; name ] |> ignore

    let mutable ms = 0.0

    for i in 0 .. KafkaClusterNodes - 1 do
      let! m = waitForPort (kafkaClusterClientPort i) t0 (TimeSpan.FromSeconds 120.0)
      ms <- m

    let states = KafkaClusterNames |> List.map kafkaContainerState

    // Let the three KRaft controllers elect and the brokers finish joining before the first
    // client connects.
    do! Task.Delay 1000

    return
      { kind = kind
        cgroup = states |> List.map snd |> String.concat ","
        pid = states |> List.head |> fst
        port = kafkaClusterClientPort 0
        dataPaths = kafkaClusterDataDirs s
        startupMs = ms
        procs = [] }
  }

/// Creates three Kafka bind-mounted data directories and containers on the three drives and
/// starts them. Topics use replication factor 1 in the benchmark (like Arteria's partition
/// ownership model), so partitions spread over all three brokers without copies.
let createAndStartKafkaCluster (s: Settings) (kind: Kind) =
  let dataDirs = kafkaClusterDataDirs s

  for dir in dataDirs do
    Directory.CreateDirectory dir |> ignore
    runOk "chmod" [ "0777"; dir ] |> ignore

  for i in 0 .. KafkaClusterNodes - 1 do
    let envArgs = kafkaClusterEnv i |> List.collect (fun e -> [ "-e"; e ])

    runOk
      "podman"
      ([ "create"
         "--name"
         kafkaClusterName i
         "--network"
         "host" ]
       @ containerLimitArgs s
       @ envArgs
       @ [ "-v"
           $"{dataDirs[i]}:/var/lib/kafka/data:Z"
           KafkaImage ])
    |> ignore

  startKafkaCluster s kind

let restartKafkaCluster (s: Settings) (kind: Kind) = startKafkaCluster s kind

let stopKafkaCluster () =
  let t0 = Stopwatch.GetTimestamp()
  runOk "podman" ([ "stop"; "-t"; "120" ] @ KafkaClusterNames) |> ignore
  elapsedMs t0

let removeKafkaCluster () =
  for name in KafkaClusterNames do
    run "podman" [ "rm"; "-f"; name ] |> ignore

let kafkaClusterVersion () =
  let _, out, err = run "podman" [ "logs"; List.head KafkaClusterNames ]

  Regex.Matches(out + "\n" + err, @"Kafka version: ([^\s]+)")
  |> Seq.tryLast
  |> Option.map (fun m -> m.Groups[1].Value)
  |> Option.defaultValue "unknown"
