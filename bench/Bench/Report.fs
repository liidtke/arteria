/// Raw results (JSON, CSV) and the markdown tables for bench/README.md.
module Bench.Report

open System
open System.IO
open System.Text
open System.Text.Json
open Bench.Scenarios

type BrokerInfo =
  { broker: string
    run: int
    version: string
    /// Binary size for Arteria, image size for container brokers.
    sizeBytes: int64
    /// Launch to first accepted connection, empty data directory. Arteria: through
    /// systemd-run; RabbitMQ and Kafka: `podman start` of a created container.
    startupMs: float
    /// RabbitMQ's own "Time to start RabbitMQ" from its log (NaN for other brokers).
    selfReportedStartupMs: float
    /// The same start on the data the scenarios left behind.
    restartWithDataMs: float
    stopMs: float
    diskApparentBytes: int64
    diskAllocatedBytes: int64 }

type Setting = { key: string; value: string }

type Startup = { ms: float; rssKb: int64 }

type Results =
  { environment: Setting[]
    /// Bare-binary Arteria starts (no systemd-run) on an empty data dir.
    arteriaDirectStartups: Startup[]
    brokers: BrokerInfo[]
    phases: PhaseResult[] }

let private jsonOptions = JsonSerializerOptions(WriteIndented = true, NumberHandling = Serialization.JsonNumberHandling.AllowNamedFloatingPointLiterals)

let writeJson (path: string) (r: Results) =
  File.WriteAllText(path, JsonSerializer.Serialize(r, jsonOptions))

let readJson (path: string) =
  JsonSerializer.Deserialize<Results>(File.ReadAllText path, jsonOptions)

let writeCsv (path: string) (phases: PhaseResult seq) =
  let fields = typeof<PhaseResult>.GetProperties()
  let sb = StringBuilder()
  sb.AppendLine(String.Join(",", fields |> Array.map _.Name)) |> ignore

  for p in phases do
    let values =
      fields
      |> Array.map (fun f ->
        match f.GetValue p with
        | :? float as x -> x.ToString("R", Globalization.CultureInfo.InvariantCulture)
        | v -> string v)

    sb.AppendLine(String.Join(",", values)) |> ignore

  File.WriteAllText(path, sb.ToString())

let private median (xs: float list) =
  let s = xs |> List.filter (fun x -> not (Double.IsNaN x)) |> List.sort

  match s with
  | [] -> nan
  | _ when s.Length % 2 = 1 -> s[s.Length / 2]
  | _ -> (s[s.Length / 2 - 1] + s[s.Length / 2]) / 2.0

let private fmt (digits: int) (x: float) =
  if Double.IsNaN x then "n/a"
  else x.ToString("N" + string digits, Globalization.CultureInfo.InvariantCulture)

/// Median over runs, with the range when there is more than one run.
let private cell (digits: int) (xs: float list) =
  let xs = xs |> List.filter (fun x -> not (Double.IsNaN x))

  match xs with
  | [] -> "n/a"
  | [ x ] -> fmt digits x
  | _ -> $"{fmt digits (median xs)} ({fmt digits (List.min xs)} to {fmt digits (List.max xs)})"

let private table (sb: StringBuilder) (brokers: string list) (rows: (string * int * (PhaseResult -> float)) list) (phases: PhaseResult list) =
  sb.AppendLine("| Metric | " + String.Join(" | ", brokers) + " |") |> ignore
  sb.AppendLine("| --- |" + String.replicate brokers.Length " ---: |") |> ignore

  for name, digits, get in rows do
    let cells =
      brokers
      |> List.map (fun b -> phases |> List.filter (fun p -> p.broker = b) |> List.map get |> cell digits)

    sb.AppendLine($"| {name} | " + String.Join(" | ", cells) + " |") |> ignore

  sb.AppendLine() |> ignore

let private publishRows: (string * int * (PhaseResult -> float)) list =
  [ "Published msg/s", 0, _.publishedPerS
    "Confirm latency p50 (ms)", 2, _.confirmP50Ms
    "Confirm latency p99 (ms)", 2, _.confirmP99Ms
    "Confirm latency p99.9 (ms)", 2, _.confirmP999Ms ]

let private consumeRows: (string * int * (PhaseResult -> float)) list =
  [ "Consumed msg/s", 0, _.consumedPerS ]

let private e2eRows: (string * int * (PhaseResult -> float)) list =
  [ "Publish-to-delivery p50 (ms)", 2, _.e2eP50Ms
    "Publish-to-delivery p99 (ms)", 2, _.e2eP99Ms ]

let private resourceRows: (string * int * (PhaseResult -> float)) list =
  [ "Wall time (s)", 2, _.durationS
    "Broker CPU (s)", 2, _.cpuS
    "Broker CPU, average cores", 2, _.avgCores
    "Broker CPU-s per 100k msgs", 2, _.cpuSPer100k
    "RSS before (MiB)", 1, _.rssStartMb
    "RSS peak (MiB)", 1, _.rssPeakMb
    "RSS at end (MiB)", 1, _.rssEndMb
    "RSS after the settle pause (MiB)", 1, _.rssSettledMb
    "Broker read_bytes (MiB)", 1, (fun p -> float p.readBytes / 1048576.0)
    "Broker write_bytes per msg", 0, _.writeBytesPerMsg
    "cgroup block writes per msg", 0, _.cgroupWriteBytesPerMsg
    "Device flushes (whole disk)", 0, (fun p -> float p.deviceFlushes)
    "Bench client CPU (s)", 2, _.clientCpuS ]

let private idleRows: (string * int * (PhaseResult -> float)) list =
  [ "Broker CPU, average cores", 4, _.avgCores
    "RSS (MiB)", 1, _.rssEndMb
    "Threads", 0, (fun p -> float p.threadsPeak)
    "Broker write_bytes (KiB)", 1, (fun p -> float p.writeBytes / 1024.0) ]

let markdown (results: Results) =
  let r =
    {| phases = List.ofArray results.phases
       brokers = List.ofArray results.brokers
       arteriaDirectStartups = results.arteriaDirectStartups |> List.ofArray |> List.map (fun s -> s.ms, s.rssKb) |}

  let sb = StringBuilder()
  let brokers = r.phases |> List.map _.broker |> List.distinct
  let runs = r.phases |> List.map _.run |> List.distinct |> List.length

  if runs > 1 then
    sb.AppendLine($"Each cell is the median of {runs} runs, with the range in parentheses.\n") |> ignore

  match results.environment |> Array.tryFind (fun e -> e.key = "resource limits") with
  | Some limits -> sb.AppendLine($"Broker limits: {limits.value}.\n") |> ignore
  | None -> ()

  match results.environment |> Array.tryFind (fun e -> e.key = "cluster drives") with
  | Some drives -> sb.AppendLine($"Cluster node data: {drives.value}.\n") |> ignore
  | None -> ()

  sb.AppendLine("### Footprint\n") |> ignore

  let info (b: string) = r.brokers |> List.filter (fun i -> i.broker = b)

  let infoRows: (string * int * (BrokerInfo -> float)) list =
    [ "Binary or image size (MB)", 1, (fun i -> float i.sizeBytes / 1e6)
      "Start to first accepted connection, empty data (ms)", 0, _.startupMs
      "Broker-reported start time (ms)", 0, _.selfReportedStartupMs
      "Start on the data left by the runs (ms)", 0, _.restartWithDataMs
      "Stop after the runs, SIGTERM to exit (ms)", 0, _.stopMs
      "Data on disk after the runs, apparent (MiB)", 1, (fun i -> float i.diskApparentBytes / 1048576.0)
      "Data on disk after the runs, allocated (MiB)", 1, (fun i -> float i.diskAllocatedBytes / 1048576.0) ]

  sb.AppendLine("| Metric | " + String.Join(" | ", brokers) + " |") |> ignore
  sb.AppendLine("| --- |" + String.replicate brokers.Length " ---: |") |> ignore

  for name, digits, get in infoRows do
    let cells = brokers |> List.map (fun b -> info b |> List.map get |> cell digits)
    sb.AppendLine($"| {name} | " + String.Join(" | ", cells) + " |") |> ignore

  sb.AppendLine() |> ignore

  match r.arteriaDirectStartups with
  | [] -> ()
  | xs ->
    let ms = xs |> List.map fst

    sb.AppendLine(
      $"Arteria binary started directly (no systemd-run), empty data dir, {xs.Length} times: median {fmt 1 (median ms)} ms, min {fmt 1 (List.min ms)}, max {fmt 1 (List.max ms)}; RSS at that moment {fmt 1 (median (xs |> List.map (snd >> float)) / 1024.0)} MiB.\n"
    )
    |> ignore

  let order =
    r.phases
    |> List.map (fun p -> p.scenario, p.phase)
    |> List.distinct

  for scenario, phase in order do
    let ps = r.phases |> List.filter (fun p -> p.scenario = scenario && p.phase = phase)
    let p0 = ps.Head

    if phase = "idle" then
      sb.AppendLine($"### {scenario}: idle {p0.durationS:F0} s\n") |> ignore
      table sb brokers idleRows ps
    else
      let mixed = scenario.StartsWith "mixed-"
      let what = if mixed then $"mixed messages, bodies averaging {p0.size} B" else $"messages of {p0.size} B"
      let count = string p0.messages

      let shape =
        match phase with
        | "drain" -> $"{count} {what}, {p0.consumers} consumers draining the backlog"
        | _ ->
          $"{count} {what}, {p0.publishers} publisher(s) x {p0.window} unconfirmed, {p0.consumers} consumers"

      sb.AppendLine($"### {scenario}: {phase}\n\n{shape}\n") |> ignore

      let rows =
        match phase with
        | "publish" -> publishRows @ resourceRows
        | "drain" -> consumeRows @ resourceRows
        | _ when mixed -> publishRows @ consumeRows @ resourceRows
        | _ -> publishRows @ consumeRows @ e2eRows @ resourceRows

      table sb brokers rows ps

  sb.ToString()
