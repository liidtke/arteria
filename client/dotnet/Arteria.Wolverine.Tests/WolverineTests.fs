/// Two kinds of Wolverine host talking through a running broker at ARTERIA_TEST (skipped when
/// it is not set): a publisher with no handlers and "accounting" instances that handle
/// `OrderPlaced`.
module Arteria.Wolverine.Tests.WolverineTests

open System
open System.Collections.Concurrent
open System.Threading.Tasks
open Microsoft.Extensions.DependencyInjection
open Microsoft.Extensions.Hosting
open NUnit.Framework
open Wolverine
open Arteria
open Arteria.Wolverine

type OrderPlaced = { id: int; run: string }

/// What one host received.
type Sink(name: string) =
  member _.Name = name
  member val Received = ConcurrentQueue<OrderPlaced>() with get

/// Every sink across the hosts of one test.
type Hub() =
  member val Sinks = ConcurrentBag<Sink>() with get

  member this.Total(run: string) =
    this.Sinks |> Seq.sumBy (fun s -> s.Received |> Seq.filter (fun m -> m.run = run) |> Seq.length)

/// Fails the first delivery of every message whose id is negative.
type OrderPlacedHandler(sink: Sink) =
  static member val Failed = ConcurrentDictionary<string, int>() with get

  member _.Handle(m: OrderPlaced) =
    if m.id < 0 && OrderPlacedHandler.Failed.TryAdd($"{m.run}/{m.id}", 1) then
      failwith "first delivery fails"

    sink.Received.Enqueue m

let private target () =
  match Environment.GetEnvironmentVariable "ARTERIA_TEST" with
  | null
  | "" ->
    Assert.Ignore "ARTERIA_TEST is not set"
    "", 0
  | t ->
    let i = t.LastIndexOf ':'
    t[.. i - 1], int t[i + 1 ..]

let private token () =
  match Environment.GetEnvironmentVariable "ARTERIA_TEST_TOKEN" with
  | null
  | "" -> "secret"
  | t -> t

let private host (serviceName: string) (subscription: string) (handles: bool) (sink: Sink) =
  task {
    let host, port = target ()

    let builder =
      Host
        .CreateDefaultBuilder()
        .UseWolverine(fun opts ->
          opts.ServiceName <- serviceName
          opts.Discovery.DisableConventionalDiscovery() |> ignore

          if handles then
            opts.Discovery.IncludeType<OrderPlacedHandler>() |> ignore

          opts.Services.AddSingleton(sink) |> ignore

          opts.UseArteria(fun a ->
            a.SubscriptionName <- subscription
            a.Retry <- { Arteria.Wire.Retry.Default with minMs = 50u; maxMs = 50u }
            a.Client <-
              { ClientOptions.Default with
                  connection =
                    { ConnectionOptions.Default with
                        host = host
                        port = port
                        name = serviceName
                        token = token () } })
          |> ignore)

    let h = builder.Build()
    do! h.StartAsync()
    return h
  }

let rec private waitFor (cond: unit -> bool) (until: DateTime) =
  task {
    if cond () then return true
    elif DateTime.UtcNow > until then return false
    else
      do! Task.Delay 50
      return! waitFor cond until
  }

[<Test>]
let ``live: a published event reaches exactly one of two instances of the handling app`` () =
  task {
    let run = Guid.NewGuid().ToString("N")
    let subscription = $"live-accounting-{run}"
    let a1 = Sink "accounting-1"
    let a2 = Sink "accounting-2"
    let! h1 = host "accounting" subscription true a1
    let! h2 = host "accounting" subscription true a2
    let! publisher = host "works" $"live-works-{run}" false (Sink "works")
    let bus = publisher.Services.GetRequiredService<IMessageBus>()
    let n = 40

    for i in 1..n do
      do! bus.PublishAsync({ id = i; run = run })

    let count () =
      (a1.Received |> Seq.filter (fun m -> m.run = run) |> Seq.length)
      + (a2.Received |> Seq.filter (fun m -> m.run = run) |> Seq.length)

    let! arrived = waitFor (fun () -> count () >= n) (DateTime.UtcNow.AddSeconds 20.0)
    do! Task.Delay 500
    let ids = Seq.append a1.Received a2.Received |> Seq.filter (fun m -> m.run = run) |> Seq.map _.id |> List.ofSeq
    Assert.That(arrived, Is.True, $"received {count ()} of {n}")
    Assert.That(ids.Length, Is.EqualTo n)
    Assert.That(Set.ofList ids |> Set.count, Is.EqualTo n)
    Assert.That(a1.Received.Count > 0 && a2.Received.Count > 0, Is.True, $"split {a1.Received.Count}/{a2.Received.Count}")

    for h in [ publisher; h1; h2 ] do
      do! h.StopAsync()
      h.Dispose()
  }

[<Test>]
let ``live: a handler failure goes back to the broker and the retry succeeds`` () =
  task {
    let run = Guid.NewGuid().ToString("N")
    let sink = Sink "accounting"
    let! h = host "accounting" $"live-accounting-{run}" true sink
    let! publisher = host "works" $"live-works-{run}" false (Sink "works")
    let bus = publisher.Services.GetRequiredService<IMessageBus>()
    do! bus.PublishAsync({ id = -1; run = run })
    let! arrived = waitFor (fun () -> sink.Received |> Seq.exists (fun m -> m.run = run)) (DateTime.UtcNow.AddSeconds 10.0)
    Assert.That(arrived, Is.True)
    Assert.That(OrderPlacedHandler.Failed.ContainsKey $"{run}/-1", Is.True)

    for x in [ publisher; h ] do
      do! x.StopAsync()
      x.Dispose()
  }
