/// Samples one broker's processes. The sampling side runs as `Bench sample ...` inside
/// `podman unshare`, because /proc/<pid>/io of a container process is only readable from the
/// rootless user namespace. Every process in the broker's cgroup is summed, so RabbitMQ's
/// beam.smp, epmd, erl_child_setup and inet_gethost all count.
module Bench.Sampler

open System
open System.Collections.Concurrent
open System.Collections.Generic
open System.Diagnostics
open System.IO
open System.Threading.Tasks
open Bench.Util

type Sample =
  { label: string
    unixMs: int64
    /// utime + stime of every process seen in the cgroup, in clock ticks (100 per second).
    /// Processes that exit keep their last value.
    cpuTicks: int64
    /// VmRSS summed over the live processes.
    rssKb: int64
    /// /proc/<pid>/io read_bytes and write_bytes, summed like cpuTicks.
    readBytes: int64
    writeBytes: int64
    procs: int
    threads: int
    /// The cgroup's own counters, as a cross-check: cpu.stat usage_usec, io.stat
    /// rbytes/wbytes (block I/O charged to the cgroup), memory.current, memory.stat anon.
    cgCpuUsec: int64
    cgReadBytes: int64
    cgWriteBytes: int64
    cgMemBytes: int64
    cgAnonBytes: int64
    /// Whole-device counters for the disk under the data directories (every process on the
    /// machine): sectors written and flush requests.
    devWriteSectors: int64
    devFlushes: int64 }

let header =
  "label,unixMs,cpuTicks,rssKb,readBytes,writeBytes,procs,threads,cgCpuUsec,cgReadBytes,cgWriteBytes,cgMemBytes,cgAnonBytes,devWriteSectors,devFlushes"

let toCsv (s: Sample) =
  String.Join(
    ",",
    [| s.label
       string s.unixMs
       string s.cpuTicks
       string s.rssKb
       string s.readBytes
       string s.writeBytes
       string s.procs
       string s.threads
       string s.cgCpuUsec
       string s.cgReadBytes
       string s.cgWriteBytes
       string s.cgMemBytes
       string s.cgAnonBytes
       string s.devWriteSectors
       string s.devFlushes |]
  )

let ofCsv (line: string) =
  let f = line.Split ','
  let l i = int64 f[i]

  { label = f[0]
    unixMs = l 1
    cpuTicks = l 2
    rssKb = l 3
    readBytes = l 4
    writeBytes = l 5
    procs = int f[6]
    threads = int f[7]
    cgCpuUsec = l 8
    cgReadBytes = l 9
    cgWriteBytes = l 10
    cgMemBytes = l 11
    cgAnonBytes = l 12
    devWriteSectors = l 13
    devFlushes = l 14 }

// ---- sampling side (inside podman unshare) ----

let private tryRead (path: string) =
  try Some(File.ReadAllText path) with _ -> None

let private field (text: string) (name: string) =
  text.Split '\n'
  |> Array.tryPick (fun line ->
    if line.StartsWith(name + ":") then
      Some(int64 (line.Substring(name.Length + 1).Trim().Split(' ')[0]))
    else
      None)
  |> Option.defaultValue 0L

let private keyed (text: string) (key: string) =
  text.Split([| ' '; '\n' |], StringSplitOptions.RemoveEmptyEntries)
  |> Array.tryPick (fun tok -> if tok.StartsWith(key + "=") then Some(int64 (tok.Substring(key.Length + 1))) else None)

type private PerPid = { mutable cpu: int64; mutable rb: int64; mutable wb: int64 }

let runSampler (cgroups: string) (intervalMs: int) (devices: string) =
  // A cluster has one cgroup per node and its nodes can sit on different drives; both
  // arguments are comma-separated there and hold one entry on a single broker.
  let cgDirs =
    cgroups.Split(',', StringSplitOptions.RemoveEmptyEntries)
    |> Array.map (fun c -> "/sys/fs/cgroup" + c)

  let devices = devices.Split(',', StringSplitOptions.RemoveEmptyEntries)
  let seen = Dictionary<int, PerPid>()
  let marks = new BlockingCollection<string>()

  Task.Run(fun () ->
    let mutable line = Console.In.ReadLine()

    while not (isNull line) do
      marks.Add line
      line <- Console.In.ReadLine()

    marks.CompleteAdding())
  |> ignore

  let sample (label: string) =
    let pids =
      cgDirs
      |> Array.collect (fun dir ->
        match tryRead (dir + "/cgroup.procs") with
        | Some t -> t.Split('\n', StringSplitOptions.RemoveEmptyEntries) |> Array.map int
        | None -> [||])
      |> Array.distinct

    let mutable rss = 0L
    let mutable threads = 0
    let mutable live = 0

    for pid in pids do
      match tryRead $"/proc/{pid}/stat", tryRead $"/proc/{pid}/status" with
      | Some stat, Some status ->
        live <- live + 1
        let rest = stat.Substring(stat.LastIndexOf ')' + 2).Split ' '
        let cpu = int64 rest[11] + int64 rest[12]
        rss <- rss + field status "VmRSS"
        threads <- threads + int (field status "Threads")

        let rb, wb =
          match tryRead $"/proc/{pid}/io" with
          | Some io -> field io "read_bytes", field io "write_bytes"
          | None -> -1L, -1L

        match seen.TryGetValue pid with
        | true, p ->
          p.cpu <- cpu
          p.rb <- rb
          p.wb <- wb
        | _ -> seen[pid] <- { cpu = cpu; rb = rb; wb = wb }
      | _ -> ()

    let sum f = seen.Values |> Seq.sumBy f
    let sumIo f = if seen.Values |> Seq.exists (fun p -> f p < 0L) then -1L else sum f

    let cgCpuUsec =
      cgDirs
      |> Array.sumBy (fun dir ->
        let cpuStat = tryRead (dir + "/cpu.stat") |> Option.defaultValue ""

        cpuStat.Split('\n')
        |> Array.tryPick (fun l -> if l.StartsWith "usage_usec " then Some(int64 (l.Substring 11)) else None)
        |> Option.defaultValue 0L)

    let ioSum key =
      cgDirs
      |> Array.sumBy (fun dir ->
        let ioStat = tryRead (dir + "/io.stat") |> Option.defaultValue ""

        ioStat.Split('\n', StringSplitOptions.RemoveEmptyEntries)
        |> Array.sumBy (fun l -> keyed l key |> Option.defaultValue 0L))

    let anon =
      cgDirs
      |> Array.sumBy (fun dir ->
        let memStat = tryRead (dir + "/memory.stat") |> Option.defaultValue ""

        memStat.Split '\n'
        |> Array.tryPick (fun l -> if l.StartsWith "anon " then Some(int64 (l.Substring 5)) else None)
        |> Option.defaultValue 0L)

    let cgMemBytes =
      cgDirs
      |> Array.sumBy (fun dir ->
        tryRead (dir + "/memory.current")
        |> Option.map (fun t -> int64 (t.Trim()))
        |> Option.defaultValue 0L)

    let devSum i =
      devices
      |> Array.sumBy (fun device ->
        let dev =
          (tryRead $"/sys/block/{device}/stat" |> Option.defaultValue "").Split(' ', StringSplitOptions.RemoveEmptyEntries)

        if dev.Length > i then int64 dev[i] else 0L)

    { label = label
      unixMs = unixMs ()
      cpuTicks = sum _.cpu
      rssKb = rss
      readBytes = sumIo _.rb
      writeBytes = sumIo _.wb
      procs = live
      threads = threads
      cgCpuUsec = cgCpuUsec
      cgReadBytes = ioSum "rbytes"
      cgWriteBytes = ioSum "wbytes"
      cgMemBytes = cgMemBytes
      cgAnonBytes = anon
      devWriteSectors = devSum 6
      devFlushes = devSum 15 }

  Console.Out.WriteLine header
  Console.Out.Flush()
  let mutable go = true

  while go do
    let mutable mark = null

    let label =
      if marks.TryTake(&mark, intervalMs) then Some mark
      elif marks.IsCompleted then None
      else Some "tick"

    match label with
    | Some l ->
      Console.Out.WriteLine(toCsv (sample l))
      Console.Out.Flush()
    | None -> go <- false

  0

// ---- controlling side ----

/// Starts a sampler for `cgroup` and collects its samples. `Mark` takes a sample at once and
/// returns it, so phase boundaries do not depend on the 200 ms tick.
///
/// With `unshare`, the sampler runs inside `podman unshare`: it can then read /proc/<pid>/io
/// of container processes, but no longer that of host processes, so Arteria is sampled without.
type SamplerHandle(cgroup: string, intervalMs: int, device: string, unshare: bool) =
  let samples = List<Sample>()
  let waiting = ConcurrentDictionary<string, TaskCompletionSource<Sample>>()

  let command = [ Environment.ProcessPath; "sample"; cgroup; string intervalMs; device ]
  let command = if unshare then "podman" :: "unshare" :: command else command

  let psi =
    ProcessStartInfo(
      command.Head,
      RedirectStandardInput = true,
      RedirectStandardOutput = true,
      RedirectStandardError = false
    )

  do
    for a in command.Tail do
      psi.ArgumentList.Add a

  let proc = Process.Start psi
  let ready = TaskCompletionSource()

  let reader =
    Task.Run(fun () ->
      let mutable line = proc.StandardOutput.ReadLine()

      while not (isNull line) do
        if line = header then
          ready.TrySetResult() |> ignore
        else
          let s = ofCsv line
          lock samples (fun () -> samples.Add s)

          match waiting.TryRemove s.label with
          | true, tcs -> tcs.TrySetResult s |> ignore
          | _ -> ()

        line <- proc.StandardOutput.ReadLine())

  /// Waits for the sampler and checks that it can read every counter.
  member this.Ready =
    task {
      do! ready.Task.WaitAsync(TimeSpan.FromSeconds 20.0)
      let! s = this.Mark "ready"

      if s.writeBytes < 0L || s.procs = 0 then
        failwithf "sampler cannot read /proc/<pid>/io or finds no process in %s: %A" cgroup s
    }

  member _.Mark(label: string) : Task<Sample> =
    let tcs = TaskCompletionSource<Sample>(TaskCreationOptions.RunContinuationsAsynchronously)
    waiting[label] <- tcs
    proc.StandardInput.WriteLine label
    proc.StandardInput.Flush()
    tcs.Task.WaitAsync(TimeSpan.FromSeconds 10.0)

  /// Every sample so far, in order.
  member _.Samples = lock samples (fun () -> samples.ToArray())

  /// Samples taken from `a` to `b` inclusive (by time).
  member this.Between(a: Sample, b: Sample) =
    this.Samples |> Array.filter (fun s -> s.unixMs >= a.unixMs && s.unixMs <= b.unixMs)

  member _.Stop() =
    task {
      proc.StandardInput.Close()
      do! reader
      do! proc.WaitForExitAsync()
    }
