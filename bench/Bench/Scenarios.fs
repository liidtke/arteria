/// The workload: publishers with a window of unconfirmed messages, optional consumers, and a
/// drain of what the publish-only scenarios left in the queue.
module Bench.Scenarios

open System
open System.Buffers.Binary
open System.Diagnostics
open System.IO
open System.Threading
open System.Threading.Tasks
open Bench.Util
open Bench.Sampler
open Bench.Brokers
open Bench.Clients

type Scenario =
  { id: string
    publishers: int
    /// Unconfirmed messages each publisher may have out; 1 is publish-and-wait.
    window: int
    /// Consumers acking while the publishers run.
    consumers: int
    messages: int
    size: int
    /// After a publish-only run, consume the backlog with `DrainConsumers` as its own phase.
    drain: bool }

let DrainConsumers = 4

type PhaseResult =
  { broker: string
    run: int
    scenario: string
    phase: string
    publishers: int
    window: int
    consumers: int
    size: int
    messages: int
    durationS: float
    publishedPerS: float
    consumedPerS: float
    confirmP50Ms: float
    confirmP90Ms: float
    confirmP99Ms: float
    confirmP999Ms: float
    confirmMaxMs: float
    e2eP50Ms: float
    e2eP99Ms: float
    publishErrors: int
    delivered: int
    cpuS: float
    avgCores: float
    cpuSPer100k: float
    cgroupCpuS: float
    rssStartMb: float
    rssPeakMb: float
    rssEndMb: float
    rssSettledMb: float
    cgroupAnonPeakMb: float
    threadsPeak: int
    readBytes: int64
    writeBytes: int64
    writeBytesPerMsg: float
    cgroupWriteBytes: int64
    cgroupWriteBytesPerMsg: float
    deviceWriteBytes: int64
    deviceFlushes: int64
    clientCpuS: float
    loadAvg1: float }

let private mb (kb: int64) = float kb / 1024.0

let private loadAvg () =
  float (File.ReadAllText("/proc/loadavg").Split(' ')[0])

let private clientCpu () =
  Process.GetCurrentProcess().TotalProcessorTime.TotalSeconds

/// What a phase did, besides what the sampler saw.
type Work =
  { messages: int
    publishS: float
    consumeS: float
    confirms: float[]
    e2e: float[]
    errors: int
    delivered: int }

let NoWork =
  { messages = 0
    publishS = 0.0
    consumeS = 0.0
    confirms = [||]
    e2e = [||]
    errors = 0
    delivered = 0 }

let private result
  (kind: Kind)
  (run: int)
  (sc: Scenario)
  (phase: string)
  (samples: Sample[])
  (a: Sample)
  (b: Sample)
  (settled: Sample)
  (w: Work)
  (clientS: float)
  (load: float)
  =
  let dur = float (b.unixMs - a.unixMs) / 1000.0
  let cpu = float (b.cpuTicks - a.cpuTicks) / 100.0
  let per n (x: float) = if w.messages > 0 then x / float w.messages * n else nan
  let confirms = Array.sort w.confirms
  let e2e = Array.sort w.e2e
  let rate (s: float) = if s > 0.0 then float w.messages / s else nan

  { broker = kind.Name
    run = run
    scenario = sc.id
    phase = phase
    publishers = sc.publishers
    window = sc.window
    consumers = (if phase = "drain" then DrainConsumers else sc.consumers)
    size = sc.size
    messages = w.messages
    durationS = dur
    publishedPerS = rate w.publishS
    consumedPerS = rate w.consumeS
    confirmP50Ms = percentile confirms 50.0
    confirmP90Ms = percentile confirms 90.0
    confirmP99Ms = percentile confirms 99.0
    confirmP999Ms = percentile confirms 99.9
    confirmMaxMs = (if confirms.Length > 0 then Array.last confirms else nan)
    e2eP50Ms = percentile e2e 50.0
    e2eP99Ms = percentile e2e 99.0
    publishErrors = w.errors
    delivered = w.delivered
    cpuS = cpu
    avgCores = cpu / dur
    cpuSPer100k = per 100000.0 cpu
    cgroupCpuS = float (b.cgCpuUsec - a.cgCpuUsec) / 1e6
    rssStartMb = mb a.rssKb
    rssPeakMb = samples |> Array.map _.rssKb |> Array.max |> mb
    rssEndMb = mb b.rssKb
    rssSettledMb = mb settled.rssKb
    cgroupAnonPeakMb = (samples |> Array.map _.cgAnonBytes |> Array.max |> float) / 1048576.0
    threadsPeak = samples |> Array.map _.threads |> Array.max
    readBytes = b.readBytes - a.readBytes
    writeBytes = b.writeBytes - a.writeBytes
    writeBytesPerMsg = per 1.0 (float (b.writeBytes - a.writeBytes))
    cgroupWriteBytes = b.cgWriteBytes - a.cgWriteBytes
    cgroupWriteBytesPerMsg = per 1.0 (float (b.cgWriteBytes - a.cgWriteBytes))
    deviceWriteBytes = (b.devWriteSectors - a.devWriteSectors) * 512L
    deviceFlushes = b.devFlushes - a.devFlushes
    clientCpuS = clientS
    loadAvg1 = load }

/// Pause after a phase before the last sample (RSS "settled"); --settle sets it.
let mutable SettleMs = 5000

/// Marks the start, runs `work`, marks the end, waits `SettleMs` and marks again.
let measure (kind: Kind) (run: int) (sampler: SamplerHandle) (sc: Scenario) (phase: string) (work: unit -> Task<Work>) =
  task {
    let label = $"{kind.Name}/{run}/{sc.id}/{phase}"
    let load = loadAvg ()
    let c0 = clientCpu ()
    let! a = sampler.Mark(label + "/start")
    let! w = work ()
    let! b = sampler.Mark(label + "/end")
    let c1 = clientCpu ()
    do! Task.Delay SettleMs
    let! settled = sampler.Mark(label + "/settled")
    let r = result kind run sc phase (sampler.Between(a, b)) a b settled w (c1 - c0) load

    log
      $"{label}: {r.durationS:F1} s, pub {r.publishedPerS:F0}/s, con {r.consumedPerS:F0}/s, p50 {r.confirmP50Ms:F2} ms, p99 {r.confirmP99Ms:F2} ms, cpu {r.cpuS:F2} s, rss {r.rssStartMb:F1}/{r.rssPeakMb:F1}/{r.rssEndMb:F1} MB, wr {r.writeBytesPerMsg:F0} B/msg"

    return r
  }

let idle (kind: Kind) (run: int) (sampler: SamplerHandle) (name: string) (seconds: int) =
  let sc =
    { id = name
      publishers = 0
      window = 0
      consumers = 0
      messages = 0
      size = 0
      drain = false }

  measure kind run sampler sc "idle" (fun () ->
    task {
      do! Task.Delay(seconds * 1000)
      return NoWork
    })

/// Counts deliveries and records end-to-end latency from the timestamp in the body.
type private Counter(expected: int) =
  let e2e = Array.create expected nan
  let mutable count = 0
  let all = TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously)
  let mutable lastTs = 0L

  member _.On(sentTs: int64) =
    let n = Interlocked.Increment &count

    if n <= expected then
      e2e[n - 1] <- elapsedMs sentTs

    if n = expected then
      lastTs <- Stopwatch.GetTimestamp()
      all.TrySetResult() |> ignore

  member _.All = all.Task
  member _.Count = count
  member _.LastTs = lastTs
  member _.Latencies = e2e |> Array.filter (fun x -> not (Double.IsNaN x))

let private template (size: int) =
  let b = Array.zeroCreate<byte> size
  Random(size).NextBytes b
  b

/// One publisher: keeps up to `window` messages unconfirmed and records each confirm latency.
let private publishLoop (pub: IPublisher) (n: int) (window: int) (body: byte[]) (lat: float[]) (offset: int) =
  task {
    use sem = new SemaphoreSlim(window, window)
    let remaining = ref n
    let errors = ref 0
    let finished = TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously)

    for i in 0 .. n - 1 do
      do! sem.WaitAsync()
      let msg = Array.copy body
      let t0 = Stopwatch.GetTimestamp()
      BinaryPrimitives.WriteInt64LittleEndian(msg.AsSpan(), t0)
      let t = pub.Publish msg

      t.ContinueWith(
        (fun (t: Task) ->
          lat[offset + i] <- elapsedMs t0

          if t.IsFaulted then
            if Interlocked.Increment &errors.contents = 1 then
              log $"first publish error: {t.Exception.InnerException.Message}"

          sem.Release() |> ignore

          if Interlocked.Decrement &remaining.contents = 0 then
            finished.TrySetResult() |> ignore),
        TaskContinuationOptions.ExecuteSynchronously
      )
      |> ignore

    do! finished.Task
    return errors.Value
  }

let Timeout = TimeSpan.FromMinutes 20.0

let disposeAll (xs: #IAsyncDisposable seq) =
  task {
    for x in xs do
      try
        do! x.DisposeAsync()
      with e ->
        log $"dispose: {e.Message}"
  }

let runScenario (kind: Kind) (run: int) (sampler: SamplerHandle) (sc: Scenario) =
  task {
    let topic = $"bench-{sc.id}"
    let names = { topic = topic; subscription = $"bench-{sc.id}-sub"; topics = [ topic ] }

    do! declare kind names
    let! pubs = Task.WhenAll [ for i in 0 .. sc.publishers - 1 -> publisher kind names sc.size i ]
    let! cons = Task.WhenAll [ for i in 0 .. sc.consumers - 1 -> consumer kind names i ]
    let body = template sc.size
    let each = sc.messages / sc.publishers
    let lat = Array.zeroCreate<float> (each * sc.publishers)
    let counter = Counter(each * sc.publishers)
    do! Task.Delay 1000

    let phase = if sc.consumers > 0 then "publish+consume" else "publish"

    let! main =
      measure kind run sampler sc phase (fun () ->
        task {
          let t0 = Stopwatch.GetTimestamp()

          for c in cons do
            do! c.Start counter.On

          let! errors =
            Task.WhenAll [ for i, p in Array.indexed pubs -> publishLoop p each sc.window body lat (i * each) ]

          let publishS = elapsedMs t0 / 1000.0

          let errors = Array.sum errors

          if sc.consumers > 0 then
            if errors = 0 then
              do! counter.All.WaitAsync Timeout
            else
              // Refused messages never arrive; give the rest a moment and move on.
              log $"{errors} publishes failed"
              do! Task.Delay 5000

          let consumeS =
            if sc.consumers > 0 then
              float (counter.LastTs - t0) / float Stopwatch.Frequency
            else
              0.0

          return
            { messages = lat.Length
              publishS = publishS
              consumeS = consumeS
              confirms = lat
              e2e = counter.Latencies
              errors = errors
              delivered = counter.Count }
        })

    do! disposeAll pubs
    do! disposeAll cons

    if not sc.drain then
      return [ main ]
    else
      let! drainers = Task.WhenAll [ for i in 0 .. DrainConsumers - 1 -> consumer kind names (100 + i) ]
      let drained = Counter(lat.Length - main.publishErrors)
      do! Task.Delay 1000

      let! drain =
        measure kind run sampler sc "drain" (fun () ->
          task {
            let t0 = Stopwatch.GetTimestamp()

            for c in drainers do
              do! c.Start drained.On

            do! drained.All.WaitAsync Timeout

            return
              { NoWork with
                  messages = lat.Length - main.publishErrors
                  consumeS = float (drained.LastTs - t0) / float Stopwatch.Frequency
                  delivered = drained.Count }
          })

      do! disposeAll drainers
      return [ main; drain ]
  }
