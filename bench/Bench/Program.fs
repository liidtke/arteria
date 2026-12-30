module Bench.Program

open System
open System.IO
open System.Security.Cryptography
open System.Threading.Tasks
open Bench.Util
open Bench.Sampler
open Bench.Brokers
open Bench.Scenarios
open Bench.Mixed
open Bench.Report

let IntervalMs = 200
let mutable IdleSeconds = 10

let scenarios (scale: float) =
  let n (x: int) = max 800 (int (float x * scale) / 800 * 800)

  let s id pubs window cons count size drain =
    { id = id
      publishers = pubs
      window = window
      consumers = cons
      messages = n count
      size = size
      drain = drain }

  // warmup is measured like the rest but left out of the write-up.
  [ s "warmup" 8 256 0 40_000 1024 true
    s "a-1k" 1 1 0 20_000 1024 true
    s "b-1k" 8 256 0 1_000_000 1024 true
    s "c-1k" 8 256 4 1_000_000 1024 false
    s "a-16k" 1 1 0 20_000 16384 true
    s "b-16k" 8 256 0 400_000 16384 true
    s "c-16k" 8 256 4 400_000 16384 false ]

/// The mixed scenarios: a paced steady load, a burst, and a burst while sub-b has no consumer
/// followed by its catch-up. `scale` 1 is 30 s of steady load and a 40,000 message burst.
let mixedScenarios (scale: float) =
  let users = max 400 (int (20_000.0 * scale) / 100 * 100)
  let seconds = max 5 (int (30.0 * scale))

  [ { id = "mixed-warmup"; plan = burstPlan 400; offline = [] }
    { id = "mixed-steady"; plan = steadyPlan 500 seconds; offline = [] }
    { id = "mixed-burst"; plan = burstPlan users; offline = [] }
    { id = "mixed-backlog"; plan = burstPlan users; offline = [ SubB ] } ]

/// The block device under `path`, for /sys/block/<dev>/stat.
let deviceOf (path: string) =
  let source = runOk "findmnt" [ "-no"; "SOURCE"; "--target"; path ]
  let dev = source.Split('[')[0]
  let parent = runOk "lsblk" [ "-no"; "PKNAME"; dev ]
  if parent = "" then Path.GetFileName dev else parent

/// The block device(s) under a broker's data: one for a single node, every cluster drive for
/// a three-node cluster.
let devicesFor (s: Settings) (kind: Kind) =
  let roots =
    if kind = ArteriaCluster || kind = KafkaCluster then s.clusterDrives else [ s.dataRoot ]

  roots |> List.map deviceOf |> List.distinct |> String.concat ","

let runBroker (s: Settings) (kind: Kind) (run: int) (scale: float) (suite: string) =
  task {
    log $"== {kind.Name}, run {run}"
    let devices = devicesFor s kind

    let! r =
      match kind with
      | k when k.IsArteriaBroker -> startArteria s k
      | Kafka -> createAndStartKafka s kind
      | KafkaCluster -> createAndStartKafkaCluster s kind
      | _ -> createAndStartRabbit s kind

    log $"{kind.Name}: accepting connections after {r.startupMs:F0} ms (pid {r.pid}, cgroup {r.cgroup})"

    let version, size, selfStart =
      match kind with
      | k when k.IsArteriaBroker ->
        let rev = runOk "git" [ "-C"; s.benchDir; "describe"; "--always"; "--dirty" ]
        let nodes = if kind = ArteriaCluster then $", {ClusterNodes.Length} nodes" else ""
        $"{kind.Sync} sync{nodes}, checkout {rev}", FileInfo(s.binary).Length, nan
      | Kafka -> kafkaVersion (), kafkaImageSize (), nan
      | KafkaCluster -> kafkaClusterVersion (), kafkaImageSize (), nan
      | _ -> rabbitVersion (), rabbitImageSize (), rabbitSelfReportedStartMs ()

    let sampler = SamplerHandle(r.cgroup, IntervalMs, devices, not kind.IsArteriaBroker)
    do! sampler.Ready
    let phases = ResizeArray()
    let! p = idle kind run sampler "idle-start" IdleSeconds
    phases.Add p

    if suite <> "synthetic" then
      for ws in mixedScenarios scale do
        let! ps = runMixed kind run sampler ws
        phases.AddRange ps

    if suite <> "mixed" then
      for sc in scenarios scale do
        let! ps = runScenario kind run sampler sc
        phases.AddRange ps

    let! p = idle kind run sampler "idle-after" IdleSeconds
    phases.Add p
    do! sampler.Stop()
    let apparent, allocated = diskUsageMany r.dataPaths

    log $"{kind.Name}: data {apparent / 1048576L} MiB apparent, {allocated / 1048576L} MiB allocated"

    let samplesPath = Path.Combine(s.results, $"samples-{kind.Name}-{run}.csv")

    File.WriteAllLines(samplesPath, Array.append [| header |] (sampler.Samples |> Array.map toCsv))

    let! stopMs =
      match kind with
      | k when k.IsArteriaBroker -> stopArteria r
      | Kafka -> Task.FromResult(stopKafka ())
      | KafkaCluster -> Task.FromResult(stopKafkaCluster ())
      | _ -> Task.FromResult(stopRabbit ())

    log $"{kind.Name}: stopped in {stopMs:F0} ms; starting again on its data"

    let! r2 =
      match kind with
      | k when k.IsArteriaBroker -> startArteria s k
      | Kafka -> restartKafka kind
      | KafkaCluster -> restartKafkaCluster s kind
      | _ -> restartRabbit kind

    let sampler2 = SamplerHandle(r2.cgroup, IntervalMs, devices, not kind.IsArteriaBroker)
    do! sampler2.Ready
    let! p = idle kind run sampler2 "idle-restarted" IdleSeconds
    phases.Add p
    do! sampler2.Stop()

    if kind.IsArteriaBroker then
      let! _ = stopArteria r2

      for d in r.dataPaths do
        removeDataDir d
    else
      match kind with
      | Kafka ->
        stopKafka () |> ignore
        removeKafka ()
      | KafkaCluster ->
        stopKafkaCluster () |> ignore
        removeKafkaCluster ()

        for d in r.dataPaths do
          removeDataDir d
      | _ ->
        stopRabbit () |> ignore
        removeRabbit ()

    let info =
      { broker = kind.Name
        run = run
        version = version
        sizeBytes = size
        startupMs = r.startupMs
        selfReportedStartupMs = selfStart
        restartWithDataMs = r2.startupMs
        stopMs = stopMs
        diskApparentBytes = apparent
        diskAllocatedBytes = allocated }

    return info, List.ofSeq phases
  }

let environment (s: Settings) =
  let sha =
    use f = File.OpenRead s.binary
    Convert.ToHexStringLower(SHA256.HashData f)

  let cpuLine = File.ReadAllLines "/proc/cpuinfo" |> Array.find (fun l -> l.StartsWith "model name")
  let cpu = cpuLine.Substring(cpuLine.IndexOf ':' + 1).Trim()

  let _, clientDiff, _ =
    run "git" [ "-C"; s.benchDir; "diff"; "--stat"; "58f202e"; "--"; "../client/dotnet/Arteria.Client" ]

  let imageInfo (image: string) =
    let code, out, _ = run "podman" [ "image"; "inspect"; "--format"; "{{.Id}} {{.Created}}"; image ]
    if code = 0 then out else "not found"

  let limits =
    let cpus = if s.cpus > 0 then $"{s.cpus} CPUs" else "unlimited"
    let memory = if s.memoryMb > 0 then $"{s.memoryMb} MiB" else "unlimited"
    $"per broker/node cgroup: CPU {cpus}, memory {memory}"

  let clusterDrives =
    s.clusterDrives
    |> List.mapi (fun i root ->
      let fs = runOk "findmnt" [ "-no"; "SOURCE,FSTYPE"; "--target"; root ]
      $"{ClusterNodes[i]}: {root} ({fs})")
    |> String.concat "; "

  [| "date", DateTimeOffset.Now.ToString("o")
     "kernel", runOk "uname" [ "-r" ]
     "cpu", cpu
     "cores", string Environment.ProcessorCount
     "memory", (File.ReadAllLines "/proc/meminfo")[0]
     "filesystem", runOk "findmnt" [ "-no"; "SOURCE,FSTYPE,OPTIONS"; "--target"; s.dataRoot ]
     "cluster drives", clusterDrives
     "dotnet", Environment.Version.ToString()
     "arteria binary", s.binary
     "arteria sha256", sha
     "arteria client diff vs 58f202e", (if clientDiff = "" then "none" else clientDiff)
     "resource limits", limits
     "rabbitmq image", imageInfo RabbitImage
     "kafka image", imageInfo KafkaImage
     "podman", runOk "podman" [ "version"; "--format"; "{{.Client.Version}}" ]
     "sample interval ms", string IntervalMs |]
  |> Array.map (fun (k, v) -> { key = k; value = v })

let rec private opts (m: Map<string, string>) (args: string list) =
  match args with
  | k :: v :: rest when k.StartsWith "--" -> opts (Map.add (k.Substring 2) v m) rest
  | [] -> m
  | x -> failwithf "bad arguments: %A" x

let bench (argv: string list) =
  task {
    let o = opts Map.empty argv
    let get k d = Map.tryFind k o |> Option.defaultValue d
    let home = Environment.GetFolderPath Environment.SpecialFolder.UserProfile

    let cpus = int (get "cpus" "6")
    let memoryMb = int (get "memory-mb" "2048")
    if cpus < 0 || memoryMb < 0 then failwith "--cpus and --memory-mb must be >= 0"

    let dataRoot = get "data" (Path.Combine(home, ".cache/arteria-bench/data"))

    let clusterDrives =
      match Map.tryFind "cluster-drives" o with
      | Some v -> v.Split(',', StringSplitOptions.RemoveEmptyEntries) |> Array.toList
      | None -> [ for _ in ClusterNodes -> dataRoot ]

    if clusterDrives.Length <> ClusterNodes.Length then
      failwithf "--cluster-drives takes %d comma-separated directories" ClusterNodes.Length

    let s =
      { binary = get "binary" (Path.Combine(home, ".cache/arteria-bench/arteria"))
        dataRoot = dataRoot
        clusterDrives = clusterDrives
        benchDir = Path.GetFullPath(get "bench-dir" ".")
        results = Path.GetFullPath(get "results" (Path.Combine(get "bench-dir" ".", "results")))
        cpus = cpus
        memoryMb = memoryMb }

    let scale = float (get "scale" "1")
    let runs = int (get "runs" "1")
    let suite = get "suite" "all"
    IdleSeconds <- int (get "idle" "10")
    SettleMs <- int (get "settle" "5000")

    if not (List.contains suite [ "all"; "mixed"; "synthetic" ]) then
      failwithf "unknown suite %s (all, mixed or synthetic)" suite

    let kinds =
      (get "brokers" "arteria,arteria-interval,rabbitmq-classic").Split(',')
      |> Array.map (function
        | "arteria" -> Arteria
        | "arteria-interval" -> ArteriaInterval
        | "arteria-cluster" -> ArteriaCluster
        | "rabbitmq-classic" -> RabbitClassic
        | "kafka" -> Kafka
        | "kafka-cluster" -> KafkaCluster
        | x -> failwithf "unknown broker %s" x)

    let roots = s.dataRoot :: s.clusterDrives |> List.distinct

    for root in roots do
      Directory.CreateDirectory root |> ignore

      if (runOk "findmnt" [ "-no"; "FSTYPE"; "--target"; root ]) = "tmpfs" then
        failwithf "data root %s is on tmpfs; fsync would cost nothing" root

    Directory.CreateDirectory s.results |> ignore
    let device = deviceOf s.dataRoot
    let clusterDrivesText = String.concat ", " s.clusterDrives

    log
      $"data in {s.dataRoot} on {device}; cluster drives {clusterDrivesText}; scale {scale}; runs {runs}; suite {suite}; limits {s.cpus} CPUs, {s.memoryMb} MiB"

    removeRabbit ()
    removeKafka ()
    removeKafkaCluster ()

    for root in s.clusterDrives |> List.distinct do
      for sub in [ "arteria-cluster"; "kafka-cluster" ] do
        removeDataDir (Path.Combine(root, sub))

    let env = environment s
    log "arteria: direct starts on an empty data dir"
    let! direct = measureArteriaStartup s 5 None
    let infos = ResizeArray()
    let phases = ResizeArray()
    let out = s.results

    let save () =
      let r =
        { environment = env
          arteriaDirectStartups = direct |> List.map (fun (ms, kb) -> { ms = ms; rssKb = kb }) |> Array.ofList
          brokers = infos.ToArray()
          phases = phases.ToArray() }

      writeJson (Path.Combine(out, "results.json")) r
      writeCsv (Path.Combine(out, "phases.csv")) phases
      File.WriteAllText(Path.Combine(out, "tables.md"), markdown r)

    for run in 1..runs do
      for kind in kinds do
        let! info, ps = runBroker s kind run scale suite
        infos.Add info
        phases.AddRange ps
        save ()

    log $"results in {out}"
    return 0
  }

[<EntryPoint>]
let main argv =
  match List.ofArray argv with
  | [ "sample"; cgroup; interval; device ] -> runSampler cgroup (int interval) device
  | [ "report"; json ] ->
    let r = readJson json
    printfn "%s" (markdown r)
    0
  | rest -> (bench rest).GetAwaiter().GetResult()
