module Bench.Util

open System
open System.Diagnostics
open System.IO
open System.Net.Sockets
open System.Runtime.InteropServices
open System.Threading.Tasks

let log (text: string) =
  eprintfn "%s %s" (DateTime.Now.ToString "HH:mm:ss.fff") text

let unixMs () = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()

let elapsedMs (t0: int64) =
  float (Stopwatch.GetTimestamp() - t0) * 1000.0 / float Stopwatch.Frequency

[<DllImport("libc", SetLastError = true)>]
extern int kill(int pid, int signal)

let SIGTERM = 15

/// Runs a command to completion and returns (exit code, stdout, stderr).
let run (file: string) (args: string list) =
  let psi = ProcessStartInfo(file, RedirectStandardOutput = true, RedirectStandardError = true)

  for a in args do
    psi.ArgumentList.Add a

  use p = Process.Start psi
  let out = p.StandardOutput.ReadToEndAsync()
  let err = p.StandardError.ReadToEndAsync()
  p.WaitForExit()
  p.ExitCode, out.Result.Trim(), err.Result.Trim()

/// Like `run`, but fails on a non-zero exit code.
let runOk (file: string) (args: string list) =
  let code, out, err = run file args

  if code <> 0 then
    failwithf "%s %s exited with %d: %s %s" file (String.Join(" ", args)) code out err

  out

/// Polls until a TCP connect to 127.0.0.1:`port` succeeds; returns the milliseconds since `t0`.
let waitForPort (port: int) (t0: int64) (timeout: TimeSpan) =
  task {
    let mutable ready = false

    while not ready do
      if elapsedMs t0 > timeout.TotalMilliseconds then
        failwithf "port %d not accepting connections after %O" port timeout

      try
        use c = new TcpClient()
        do! c.ConnectAsync("127.0.0.1", port)
        ready <- true
      with _ ->
        do! Task.Delay 2

    return elapsedMs t0
  }

/// Nearest-rank percentile of an already sorted array.
let percentile (sorted: float[]) (p: float) =
  if sorted.Length = 0 then
    nan
  else
    let rank = int (ceil (p / 100.0 * float sorted.Length)) - 1
    sorted[max 0 (min (sorted.Length - 1) rank)]

/// Apparent and allocated bytes under `path`, read inside the rootless user namespace so
/// files owned by a container user are readable.
let diskUsage (path: string) =
  let apparent = runOk "podman" [ "unshare"; "du"; "-sb"; path ]
  let allocated = runOk "podman" [ "unshare"; "du"; "-s"; "-B1"; path ]
  let first (s: string) = int64 (s.Split('\t', ' ')[0])
  first apparent, first allocated

/// Sum of apparent and allocated bytes over several directories (cluster node data dirs).
let diskUsageMany (paths: string list) =
  paths
  |> List.filter Directory.Exists
  |> List.map diskUsage
  |> List.fold (fun (a, b) (x, y) -> a + x, b + y) (0L, 0L)

/// Removes a data directory, including files a rootless container wrote under its subuid.
let removeDataDir (path: string) =
  if Directory.Exists path then
    let code, _, _ = run "podman" [ "unshare"; "rm"; "-rf"; path ]

    if code <> 0 && Directory.Exists path then
      Directory.Delete(path, true)
