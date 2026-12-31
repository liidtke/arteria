/// Two kinds of Wolverine host talking through a running broker at ARTERIA_TEST (skipped when
/// it is not set): a publisher with no handlers and "accounting" instances that handle
/// `OrderPlaced`.
module Arteria.Wolverine.Tests.WolverineTests

open System
open System.Collections.Concurrent
open System.IO
open System.Net
open System.Net.Sockets
open System.Text
open System.Threading.Tasks
open Microsoft.Extensions.DependencyInjection
open Microsoft.Extensions.Hosting
open NUnit.Framework
open Wolverine
open Arteria
open Arteria.Wire
open Arteria.Wolverine

type OrderPlaced = { id: int; run: string }

type TransformMessage = { id: int }

type TransformHandler() =
  member _.Handle(_m: TransformMessage) = ()

let private readTestFrame (stream: NetworkStream) (inbox: ResizeArray<byte>) (maxFrame: uint32) =
  task {
    let mutable frame: Frame option = None

    while frame.IsNone do
      let bytes = inbox.ToArray()

      match frameLen bytes bytes.Length maxFrame with
      | Some n ->
        let f = decodeAt bytes 0 n
        inbox.RemoveRange(0, n)
        frame <- Some f
      | None ->
        let chunk = Array.zeroCreate<byte> 65536
        let! got = stream.ReadAsync(chunk, 0, chunk.Length)

        if got = 0 then
          raise (EndOfStreamException "connection closed before the next frame")

        inbox.AddRange(chunk[0 .. got - 1])

    return frame.Value
  }

let private writeTestFrame (stream: NetworkStream) (frame: Frame) =
  task {
    let bytes = encode frame
    do! stream.WriteAsync(bytes, 0, bytes.Length)
  }

type LogCreated = { logId: int; run: string }

/// A handler whose first delivery blocks until `Release` is set, holding its subscription's credit.
type LogSink() =
  member val Received = ConcurrentQueue<LogCreated>() with get
  member val Release = TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously) with get
  member val Block = true with get, set

type LogCreatedHandler(sink: LogSink) =
  member _.Handle(m: LogCreated) =
    task {
      sink.Received.Enqueue m
      if sink.Block then do! sink.Release.Task
    }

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

let private multiHost
  (serviceName: string)
  (defaultSubscriptionName: string)
  (logSubscriptionName: string)
  (logCredit: uint32)
  (orderSink: Sink)
  (logSink: LogSink)
  =
  task {
    let host, port = target ()

    let builder =
      Host
        .CreateDefaultBuilder()
        .UseWolverine(fun opts ->
          opts.ServiceName <- serviceName
          opts.Discovery.DisableConventionalDiscovery() |> ignore
          opts.Discovery.IncludeType<OrderPlacedHandler>() |> ignore
          opts.Discovery.IncludeType<LogCreatedHandler>() |> ignore
          opts.Services.AddSingleton(orderSink) |> ignore
          opts.Services.AddSingleton(logSink) |> ignore

          opts.UseArteria(fun a ->
            a.SubscriptionName <- defaultSubscriptionName
            a.Credit <- 8u
            a.Retry <- { Arteria.Wire.Retry.Default with minMs = 50u; maxMs = 50u }
            a.AddSubscription(
              logSubscriptionName,
              fun s ->
                s.Credit <- logCredit
                s.MessageTypes.Add(typeof<LogCreated>)
            )
            |> ignore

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

[<Test>]
let ``live: one Wolverine host consumes two subscriptions with separate settings`` () =
  task {
    let run = Guid.NewGuid().ToString("N")
    let orderSink = Sink "multi-orders"
    let logSink = LogSink()
    let defaultSub = $"live-multi-{run}"
    let logSub = $"live-multi-logs-{run}"
    let! h = multiHost "multi" defaultSub logSub 1u orderSink logSink
    let! publisher = host "works" $"live-works-{run}" false (Sink "works")
    let bus = publisher.Services.GetRequiredService<IMessageBus>()

    for i in 1..3 do
      do! bus.PublishAsync({ logId = i; run = run })

    let! first = waitFor (fun () -> logSink.Received.Count >= 1) (DateTime.UtcNow.AddSeconds(10.0))
    Assert.That(first, Is.True, "no LogCreated delivery")
    do! Task.Delay 300
    Assert.That(logSink.Received.Count, Is.EqualTo 1, "credit 1 held more than one unacked delivery")

    for i in 1..2 do
      do! bus.PublishAsync({ id = i; run = run })

    let! orders = waitFor (fun () -> orderSink.Received.Count >= 2) (DateTime.UtcNow.AddSeconds(10.0))
    Assert.That(orders, Is.True, "default subscription did not receive OrderPlaced")

    logSink.Release.TrySetResult() |> ignore
    let! allLogs = waitFor (fun () -> logSink.Received.Count >= 3) (DateTime.UtcNow.AddSeconds(10.0))
    Assert.That(allLogs, Is.True, "LogCreated messages did not drain after release")
    do! Task.Delay 200

    let logIds =
      logSink.Received |> Seq.filter (fun m -> m.run = run) |> Seq.map _.logId |> List.ofSeq

    Assert.That(logIds.Length, Is.EqualTo 3)
    Assert.That(Set.ofList logIds |> Set.count, Is.EqualTo 3)

    let orderIds =
      orderSink.Received |> Seq.filter (fun m -> m.run = run) |> Seq.map _.id |> List.ofSeq

    Assert.That(orderIds.Length, Is.EqualTo 2)

    for x in [ publisher; h ] do
      do! x.StopAsync()
      x.Dispose()
  }

[<Test>]
let ``TransformDelivery exception nacks on the origin connection`` () =
  task {
    let listener = new TcpListener(IPAddress.Loopback, 0)
    listener.Start()
    let port = (listener.LocalEndpoint :?> IPEndPoint).Port
    let nacked = TaskCompletionSource<uint64 * Arteria.Wire.Action * string>(TaskCreationOptions.RunContinuationsAsynchronously)

    let server =
      task {
        try
          let! tcp = listener.AcceptTcpClientAsync()
          use tcp = tcp
          let stream = tcp.GetStream()
          let inbox = ResizeArray<byte>()
          let! hello = readTestFrame stream inbox MaxPreauthFrame
          do!
            writeTestFrame
              stream
              { corr = hello.corr
                body = Welcome(Version, 0UL, 1_048_576u, 8u, 10_000u) }
          let mutable delivered = false
          let mutable running = true

          while running do
            let! f = readTestFrame stream inbox 1_048_576u
            let corr = f.corr

            match f.body with
            | DeclareTopic _
            | DeclareSubscription _
            | Unsubscribe _
            | Credit _
            | Extend _ -> do! writeTestFrame stream { corr = corr; body = Ok }
            | Subscribe _ ->
              do! writeTestFrame stream { corr = corr; body = Ok }

              if not delivered then
                delivered <- true

                do!
                  writeTestFrame
                    stream
                    { corr = 0u
                      body =
                        Deliver
                          { tag = 5UL
                            subscription = "transform-sub"
                            topic = Naming.topicForType typeof<TransformMessage>
                            partition = 0us
                            offset = 0UL
                            attempt = 1us
                            timestampMs = 1UL
                            id = Id.New()
                            key = ""
                            headers = []
                            body = Encoding.UTF8.GetBytes "{}" } }
            | Nack(tag, action, _, reason) -> nacked.TrySetResult((tag, action, reason)) |> ignore
            | Ping -> do! writeTestFrame stream { corr = corr; body = Pong }
            | Close _ ->
              do! writeTestFrame stream { corr = corr; body = Close(0us, "") }
              running <- false
            | _ -> ()
        finally
          listener.Stop()
      }

    let builder =
      Host
        .CreateDefaultBuilder()
        .UseWolverine(fun opts ->
          opts.ServiceName <- "transform-consumer"
          opts.Discovery.DisableConventionalDiscovery() |> ignore
          opts.Discovery.IncludeType<TransformHandler>() |> ignore

          opts.UseArteria(fun a ->
            a.SubscriptionName <- "transform-sub"
            a.Client <-
              { ClientOptions.Default with
                  connection =
                    { ConnectionOptions.Default with
                        host = "127.0.0.1"
                        port = port
                        name = "transform-test"
                        token = "test" } }
            a.TransformDelivery <- Func<Delivery, Task<Delivery>>(fun _ -> raise (InvalidOperationException "boom")))
          |> ignore)

    let h = builder.Build()
    do! h.StartAsync()
    let! (tag, action, reason) = nacked.Task.WaitAsync(TimeSpan.FromSeconds 5.0)
    Assert.That(tag, Is.EqualTo 5UL)
    Assert.That(action, Is.EqualTo Arteria.Wire.Action.Retry)
    Assert.That(reason.Contains "boom", Is.True)
    do! h.StopAsync()
    h.Dispose()
    try do! server.WaitAsync(TimeSpan.FromSeconds 5.0) with _ -> ()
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
