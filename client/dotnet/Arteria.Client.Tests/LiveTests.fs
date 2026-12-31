/// Run against a broker at ARTERIA_TEST (`127.0.0.1:5680`) with ARTERIA_TEST_TOKEN (default
/// `secret`); skipped when ARTERIA_TEST is not set.
module Arteria.Client.Tests.LiveTests

open System
open NUnit.Framework
open Arteria
open Arteria.Wire

let private env name =
  Environment.GetEnvironmentVariable name |> Option.ofObj |> Option.defaultValue ""

let private options token =
  match Environment.GetEnvironmentVariable "ARTERIA_TEST" with
  | null
  | "" ->
    Assert.Ignore "ARTERIA_TEST is not set"
    ConnectionOptions.Default
  | target ->
    let i = target.LastIndexOf ':'
    let caFile = env "ARTERIA_TEST_TLS_CA"

    { ConnectionOptions.Default with
        host = target[.. i - 1]
        port = int target[i + 1 ..]
        name = "dotnet-live-test"
        token = token
        tls = not (String.IsNullOrEmpty caFile)
        caFile = caFile
        serverName = env "ARTERIA_TEST_TLS_SERVER_NAME" }

let private token () =
  match Environment.GetEnvironmentVariable "ARTERIA_TEST_TOKEN" with
  | null
  | "" -> "secret"
  | t -> t

[<Test>]
let ``live: handshake, ping and close`` () =
  task {
    let! c = Connection.ConnectAsync(options (token ()))
    Assert.That(c.Session.maxFrame, Is.GreaterThan 65536u)
    do! c.PingAsync()
    do! c.PingAsync()
    do! c.CloseAsync()
  }

[<Test>]
let ``live: an unknown token is refused`` () =
  task {
    try
      let! c = Connection.ConnectAsync(options "not-the-token")
      do! c.CloseAsync()
      Assert.Fail "expected Unauthorized"
    with BrokerError(code, _) ->
      Assert.That(code, Is.EqualTo Code.Unauthorized)
  }

let private client () =
  task {
    let c =
      new ArteriaClient(
        { ClientOptions.Default with
            connection = options (token ()) }
      )

    do! c.StartAsync()
    return c
  }

let private unique (prefix: string) = $"{prefix}-{Guid.NewGuid():N}"

[<Test>]
let ``live: concurrent publishes are batched, confirmed and all delivered once`` () =
  task {
    let! c = client ()
    let topic = unique "LiveDotnet"
    let sub = unique "live-dotnet"
    do! c.DeclareTopicAsync(topic, 2us)
    do! c.DeclareSubscriptionAsync(sub, [ topic ])
    let n = 500

    let! outcomes =
      [ for i in 1..n -> c.PublishAsync(topic, Text.Encoding.UTF8.GetBytes $"m{i}", key = $"k{i % 7}") ]
      |> Threading.Tasks.Task.WhenAll

    Assert.That(outcomes |> Array.forall (fun o -> o.code = 0us), Is.True)
    let seen = Collections.Concurrent.ConcurrentDictionary<string, int>()
    let all = Threading.Tasks.TaskCompletionSource()

    do!
      c.SubscribeAsync(
        sub,
        32u,
        fun d ->
          task {
            let body = Text.Encoding.UTF8.GetString d.body
            seen.AddOrUpdate(body, 1, fun _ v -> v + 1) |> ignore
            if seen.Count = n then all.TrySetResult() |> ignore
          }
      )

    do! all.Task.WaitAsync(TimeSpan.FromSeconds 20.0)
    Assert.That(seen.Values |> Seq.forall (fun v -> v = 1), Is.True)
    do! c.DisposeAsync()
  }

[<Test>]
let ``live: a failing handler gets the message again with the next attempt`` () =
  task {
    let! c = client ()
    let topic = unique "LiveDotnet"
    let sub = unique "live-dotnet"
    do! c.DeclareTopicAsync topic
    do! c.DeclareSubscriptionAsync(sub, [ topic ], retry = { Retry.Default with minMs = 50u; maxMs = 50u })
    let! _ = c.PublishAsync(topic, [| 1uy |])
    let attempts = Collections.Concurrent.ConcurrentQueue<uint16>()
    let done' = Threading.Tasks.TaskCompletionSource()

    do!
      c.SubscribeAsync(
        sub,
        1u,
        fun d ->
          task {
            attempts.Enqueue d.attempt
            if d.attempt = 1us then failwith "first try fails"
            done'.TrySetResult() |> ignore
          }
      )

    do! done'.Task.WaitAsync(TimeSpan.FromSeconds 10.0)
    Assert.That((List.ofSeq attempts = [ 1us; 2us ]), Is.True)
    do! c.DisposeAsync()
  }

[<Test>]
let ``live: one connection consumes two subscriptions with separate credits`` () =
  task {
    let! c = client ()
    let topic = unique "LiveDotnetMulti"
    let subA = unique "live-dotnet-a"
    let subB = unique "live-dotnet-b"
    do! c.DeclareTopicAsync topic
    do! c.DeclareSubscriptionAsync(subA, [ topic ])
    do! c.DeclareSubscriptionAsync(subB, [ topic ])

    let gotA = Collections.Concurrent.ConcurrentQueue<Delivery>()
    let gotB = Collections.Concurrent.ConcurrentQueue<Delivery>()
    let aFirst = Threading.Tasks.TaskCompletionSource()
    let aSecond = Threading.Tasks.TaskCompletionSource()
    let bAll = Threading.Tasks.TaskCompletionSource()

    do!
      c.Consume(
        subA,
        1u,
        fun d ->
          gotA.Enqueue d

          match gotA.Count with
          | 1 -> aFirst.TrySetResult() |> ignore
          | 2 -> aSecond.TrySetResult() |> ignore
          | _ -> ()
      )

    do!
      c.Consume(
        subB,
        4u,
        fun d ->
          gotB.Enqueue d
          if gotB.Count = 4 then bAll.TrySetResult() |> ignore
      )

    let! outcomes =
      [ for i in 1..4 -> c.PublishAsync(topic, Text.Encoding.UTF8.GetBytes $"m{i}") ]
      |> Threading.Tasks.Task.WhenAll

    Assert.That(outcomes |> Array.forall (fun o -> o.code = 0us), Is.True)
    do! bAll.Task.WaitAsync(TimeSpan.FromSeconds(10.0))
    do! aFirst.Task.WaitAsync(TimeSpan.FromSeconds(10.0))
    do! Threading.Tasks.Task.Delay 200
    Assert.That(gotA.Count, Is.EqualTo 1)
    Assert.That(gotB.Count, Is.EqualTo 4)

    let firstA = gotA.ToArray() |> Array.head
    do! c.AckAsync firstA.tag
    do! aSecond.Task.WaitAsync(TimeSpan.FromSeconds(10.0))
    Assert.That(gotA.Count, Is.EqualTo 2)

    for d in gotA.ToArray() do
      do! c.AckAsync d.tag

    for d in gotB.ToArray() do
      do! c.AckAsync d.tag

    do! c.DisposeAsync()
  }

[<Test>]
let ``live: publishing to an unknown topic is refused with its code`` () =
  task {
    let! c = client ()

    try
      let! _ = c.PublishAsync(unique "NoSuchTopic", [| 1uy |])
      Assert.Fail "expected UnknownTopic"
    with BrokerError(code, _) ->
      Assert.That(code, Is.EqualTo Code.UnknownTopic)

    do! c.DisposeAsync()
  }

[<Test>]
let ``live: a client skips a node that is down`` () =
  task {
    let o = options (token ())

    let c =
      new ArteriaClient(
        { ClientOptions.Default with
            connection = o
            // Port 1 refuses connections; whichever node the client starts at, it ends on the broker.
            nodes = [ "127.0.0.1:1"; $"{o.host}:{o.port}" ]
            reconnectMin = TimeSpan.FromMilliseconds 50.0 }
      )

    do! c.StartAsync(TimeSpan.FromSeconds 5.0)
    Assert.That(c.IsConnected, Is.True)
    do! (c :> IAsyncDisposable).DisposeAsync()
  }
