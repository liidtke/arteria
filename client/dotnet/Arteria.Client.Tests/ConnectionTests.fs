module Arteria.Client.Tests.ConnectionTests

open System
open System.Collections.Generic
open System.IO
open System.Net
open System.Net.Sockets
open System.Text
open System.Threading.Tasks
open NUnit.Framework
open Arteria
open Arteria.Wire

let private readFrame (stream: NetworkStream) (buffer: ResizeArray<byte>) (maxFrame: uint32) =
  task {
    let mutable frame: Frame option = None

    while frame.IsNone do
      let bytes = buffer.ToArray()

      match frameLen bytes bytes.Length maxFrame with
      | Some n ->
        let f = decodeAt bytes 0 n
        buffer.RemoveRange(0, n)
        frame <- Some f
      | None ->
        let chunk = Array.zeroCreate<byte> 65536
        let! got = stream.ReadAsync(chunk, 0, chunk.Length)

        if got = 0 then
          raise (EndOfStreamException "connection closed before the next frame")

        buffer.AddRange(chunk[0 .. got - 1])

    return frame.Value
  }

let private writeFrame (stream: NetworkStream) (frame: Frame) =
  task {
    let bytes = encode frame
    do! stream.WriteAsync(bytes, 0, bytes.Length)
  }

[<Test>]
let ``publishes pipeline several PUBLISH frames before the first confirm`` () =
  task {
    let listener = new TcpListener(IPAddress.Loopback, 0)
    listener.Start()
    let port = (listener.LocalEndpoint :?> IPEndPoint).Port
    let received = ResizeArray<string>()

    let broker =
      task {
        try
          let! tcp = listener.AcceptTcpClientAsync()
          use tcp = tcp
          tcp.NoDelay <- true
          let stream = tcp.GetStream()
          let inbox = ResizeArray<byte>()
          let! hello = readFrame stream inbox MaxPreauthFrame

          match hello.body with
          | Hello _ -> ()
          | other -> failwithf "expected HELLO, got %A" other

          do!
            writeFrame
              stream
              { corr = hello.corr
                body = Welcome(Version, 0UL, 1_048_576u, 8u, 10_000u) }

          let publishes = ResizeArray<Frame>()

          // Hold every confirm until all four frames arrive: a client that waits for each
          // confirm before sending the next frame cannot make progress.
          while publishes.Count < 4 do
            let! f = readFrame stream inbox 1_048_576u

            match f.body with
            | Publish messages ->
              for m in messages do
                received.Add(Encoding.UTF8.GetString m.body)

              publishes.Add f
            | other -> failwithf "expected PUBLISH, got %A" other

          let mutable offset = 0UL

          for f in publishes do
            match f.body with
            | Publish messages ->
              let outcomes =
                [ for _ in messages ->
                    { code = 0us
                      partition = 0us
                      offset = offset } ]

              offset <- offset + uint64 messages.Length
              do! writeFrame stream { corr = f.corr; body = Confirm outcomes }
            | _ -> ()
        finally
          listener.Stop()
      }

    let c =
      new ArteriaClient(
        { ClientOptions.Default with
            connection =
              { ConnectionOptions.Default with
                  host = "127.0.0.1"
                  port = port
                  name = "pipeline-test"
                  token = "test" }
            maxBatch = 1 }
      )

    do! c.StartAsync(TimeSpan.FromSeconds 5.0)

    let publishes =
      [ for i in 1 .. 4 -> c.PublishAsync("t", Encoding.UTF8.GetBytes $"m{i}") ]

    let! outcomes = Task.WhenAll(publishes).WaitAsync(TimeSpan.FromSeconds 5.0)
    do! broker.WaitAsync(TimeSpan.FromSeconds 5.0)
    Assert.That((List.ofSeq received = [ "m1"; "m2"; "m3"; "m4" ]), Is.True)
    Assert.That((outcomes |> Array.map _.offset = [| 0UL; 1UL; 2UL; 3UL |]), Is.True)
    do! c.DisposeAsync()
  }

let private startListener () =
  let listener = new TcpListener(IPAddress.Loopback, 0)
  listener.Start()
  listener, (listener.LocalEndpoint :?> IPEndPoint).Port

[<Test>]
let ``PublishBatchAsync sends ordered chunks and returns outcomes in order`` () =
  task {
    let listener, port = startListener()
    let received = ResizeArray<string>()
    let chunkSizes = ResizeArray<int>()

    let broker =
      task {
        try
          let! tcp = listener.AcceptTcpClientAsync()
          use tcp = tcp
          tcp.NoDelay <- true
          let stream = tcp.GetStream()
          let inbox = ResizeArray<byte>()
          let! hello = readFrame stream inbox MaxPreauthFrame

          do!
            writeFrame
              stream
              { corr = hello.corr
                body = Welcome(Version, 0UL, 1_048_576u, 8u, 10_000u) }

          let mutable next = 0UL

          for expected in [ 2; 2; 1 ] do
            let! f = readFrame stream inbox 1_048_576u

            match f.body with
            | Publish messages ->
              Assert.That(messages.Length, Is.EqualTo expected)
              chunkSizes.Add messages.Length

              for m in messages do
                received.Add(Encoding.UTF8.GetString m.body)

              let outcomes =
                [ for i in 0 .. messages.Length - 1 ->
                    { code = 0us
                      partition = 0us
                      offset = next + uint64 i } ]

              next <- next + uint64 messages.Length
              do! writeFrame stream { corr = f.corr; body = Confirm outcomes }
            | other -> failwithf "expected PUBLISH, got %A" other
        finally
          listener.Stop()
      }

    let c =
      new ArteriaClient(
        { ClientOptions.Default with
            connection =
              { ConnectionOptions.Default with
                  host = "127.0.0.1"
                  port = port
                  name = "batch-test"
                  token = "test" }
            maxBatch = 2 }
      )

    do! c.StartAsync(TimeSpan.FromSeconds 5.0)

    let messages =
      [ for i in 1 .. 5 ->
          { topic = "batch"
            key = ""
            id = Id.New()
            headers = []
            body = Encoding.UTF8.GetBytes $"m{i}" } ]

    let! outcomes = c.PublishBatchAsync messages
    Assert.That((outcomes |> List.map _.offset = [ 0UL; 1UL; 2UL; 3UL; 4UL ]), Is.True)
    Assert.That((List.ofSeq received = [ "m1"; "m2"; "m3"; "m4"; "m5" ]), Is.True)
    Assert.That((List.ofSeq chunkSizes = [ 2; 2; 1 ]), Is.True)
    do! broker.WaitAsync(TimeSpan.FromSeconds 5.0)
    do! c.DisposeAsync()
  }

[<Test>]
let ``Client rotates to another node when the first sends CLOSE(Busy)`` () =
  task {
    let l0, p0 = startListener ()
    let l1, p1 = startListener ()
    let gate = obj()
    let mutable claimed = 0
    let mutable rejected = -1
    let mutable served = -1

    let listen (listener: TcpListener) (index: int) =
      task {
        try
          let! tcp = listener.AcceptTcpClientAsync()
          use tcp = tcp
          tcp.NoDelay <- true
          let stream = tcp.GetStream()
          let inbox = ResizeArray<byte>()
          let! hello = readFrame stream inbox MaxPreauthFrame

          let shed =
            lock gate (fun () ->
              if claimed = 0 then
                claimed <- 1
                true
              else
                false)

          if shed then
            rejected <- index
            do! writeFrame stream { corr = hello.corr; body = Close(uint16 Code.Busy, "broker busy") }
          else
            served <- index

            do!
              writeFrame
                stream
                { corr = hello.corr
                  body = Welcome(Version, 0UL, 1_048_576u, 8u, 10_000u) }

            try
              while true do
                let! f = readFrame stream inbox 1_048_576u

                match f.body with
                | Close _ -> do! writeFrame stream { corr = f.corr; body = Close(0us, "") }
                | Ping -> do! writeFrame stream { corr = f.corr; body = Pong }
                | _ -> ()
            with _ ->
              ()
        with _ ->
          ()

        listener.Stop()
      }

    let b0 = listen l0 0
    let b1 = listen l1 1

    let options =
      let connection =
        { ConnectionOptions.Default with
            host = "127.0.0.1"
            port = p0
            name = "busy-test"
            token = "test" }

      { ClientOptions.Default with
          connection = connection
          nodes = [ $"127.0.0.1:{p0}"; $"127.0.0.1:{p1}" ]
          reconnectMin = TimeSpan.FromMilliseconds 10.0 }

    let c = new ArteriaClient(options)
    do! c.StartAsync(TimeSpan.FromSeconds 5.0)
    do! c.DisposeAsync()
    do! Task.WhenAll([ b0 :> Task; b1 :> Task ]).WaitAsync(TimeSpan.FromSeconds 5.0)
    Assert.That(rejected, Is.GreaterThanOrEqualTo 0, "no node rejected the first connection")
    Assert.That(served, Is.GreaterThanOrEqualTo 0, "no node served the client")
    Assert.That(served, Is.Not.EqualTo rejected)
  }

[<Test>]
let ``AckAsync batches concurrent acks into multi-tag frames`` () =
  task {
    let listener, port = startListener ()
    let acks = ResizeArray<uint64 list>()
    let received = TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously)

    let broker =
      task {
        try
          let! tcp = listener.AcceptTcpClientAsync()
          use tcp = tcp
          tcp.NoDelay <- true
          let stream = tcp.GetStream()
          let inbox = ResizeArray<byte>()
          let! hello = readFrame stream inbox MaxPreauthFrame

          do!
            writeFrame
              stream
              { corr = hello.corr
                body = Welcome(Version, 0UL, 1_048_576u, 8u, 10_000u) }

          let mutable total = 0

          while total < 20 do
            let! f = readFrame stream inbox 1_048_576u

            match f.body with
            | Ack tags ->
              acks.Add(List.ofSeq tags)
              total <- total + tags.Length
            | _ -> ()

          received.TrySetResult() |> ignore
        finally
          listener.Stop()
      }

    let c =
      new ArteriaClient(
        { ClientOptions.Default with
            connection =
              { ConnectionOptions.Default with
                  host = "127.0.0.1"
                  port = port
                  name = "ack-batch-test"
                  token = "test" } }
      )

    do! c.StartAsync(TimeSpan.FromSeconds 5.0)
    let tasks = [ for i in 1 .. 20 -> c.AckAsync(uint64 i) ]
    do! Task.WhenAll(tasks).WaitAsync(TimeSpan.FromSeconds 5.0)
    do! received.Task.WaitAsync(TimeSpan.FromSeconds 5.0)
    Assert.That(acks.Count, Is.LessThan(20))
    let all = acks |> Seq.collect id |> Seq.sort |> List.ofSeq
    Assert.That((all = [ 1UL .. 20UL ]), Is.True)
    do! c.DisposeAsync()
    do! broker.WaitAsync(TimeSpan.FromSeconds 5.0)
  }

[<Test>]
let ``DeclareTopicAsync sends min_age_ms and DeclareSubscriptionAsync accepts a sequence`` () =
  task {
    let listener, port = startListener ()
    let seen = ResizeArray<string>()

    let broker =
      task {
        try
          let! tcp = listener.AcceptTcpClientAsync()
          use tcp = tcp
          tcp.NoDelay <- true
          let stream = tcp.GetStream()
          let inbox = ResizeArray<byte>()
          let! hello = readFrame stream inbox MaxPreauthFrame

          do!
            writeFrame
              stream
              { corr = hello.corr
                body = Welcome(Version, 0UL, 1_048_576u, 8u, 10_000u) }

          for _ in 1..2 do
            let! f = readFrame stream inbox 1_048_576u

            match f.body with
            | DeclareTopic(name, partitions, maxBytes, maxAgeMs, minAgeMs) ->
              seen.Add $"topic:{name}:{partitions}:{maxBytes}:{maxAgeMs}:{minAgeMs}"
            | DeclareSubscription(name, topics, mode, _) ->
              let joined = String.concat "," topics
              seen.Add $"sub:{name}:{joined}:{int mode}"
            | other -> failwithf "unexpected frame %A" other

            do! writeFrame stream { corr = f.corr; body = Ok }
        finally
          listener.Stop()
      }

    let c =
      new ArteriaClient(
        { ClientOptions.Default with
            connection =
              { ConnectionOptions.Default with
                  host = "127.0.0.1"
                  port = port
                  name = "declare-test"
                  token = "test" } }
      )

    do! c.StartAsync(TimeSpan.FromSeconds 5.0)
    do! c.DeclareTopicAsync("T", 2us, 10UL, 20UL, 30UL)
    do! c.DeclareSubscriptionAsync("s", [| "T" |], Mode.Shared, Retry.Default)
    Assert.That((List.ofSeq seen = [ "topic:T:2:10:20:30"; "sub:s:T:0" ]), Is.True)
    do! broker.WaitAsync(TimeSpan.FromSeconds 5.0)
    do! c.DisposeAsync()
  }

[<Test>]
let ``ConnectAsync preserves bytes after WELCOME`` () =
  task {
    let listener, port = startListener ()
    let server =
      task {
        try
          let! tcp = listener.AcceptTcpClientAsync()
          use tcp = tcp
          let stream = tcp.GetStream()
          let inbox = ResizeArray<byte>()
          let! hello = readFrame stream inbox MaxPreauthFrame
          let welcome = encode { corr = hello.corr; body = Welcome(Version, 0UL, 1_048_576u, 8u, 10_000u) }
          let ping = encode { corr = 77u; body = Ping }
          let both = Array.append welcome ping
          do! stream.WriteAsync(both, 0, both.Length)
          let! pong = readFrame stream inbox 1_048_576u
          Assert.That(pong.corr, Is.EqualTo 77u)
          match pong.body with
          | Pong -> ()
          | other -> failwithf "expected PONG, got %A" other
        finally
          listener.Stop()
      }
    let options =
      { ConnectionOptions.Default with
          host = "127.0.0.1"
          port = port
          name = "trailing-test"
          token = "test" }
    let! conn = Connection.ConnectAsync(options)
    do! server.WaitAsync(TimeSpan.FromSeconds 5.0)
    do! conn.CloseAsync()
  }

[<Test>]
let ``Connection writes fail with a bounded write timeout`` () =
  task {
    let listener, port = startListener ()
    let server =
      task {
        try
          let! tcp = listener.AcceptTcpClientAsync()
          use tcp = tcp
          let stream = tcp.GetStream()
          let inbox = ResizeArray<byte>()
          let! hello = readFrame stream inbox MaxPreauthFrame
          do!
            writeFrame
              stream
              { corr = hello.corr
                body = Welcome(Version, 0UL, 16_777_216u, 8u, 10_000u) }
          do! Task.Delay 1_500
        finally
          listener.Stop()
      }
    let options =
      { ConnectionOptions.Default with
          host = "127.0.0.1"
          port = port
          name = "write-timeout-test"
          token = "test"
          writeTimeout = TimeSpan.FromMilliseconds 100.0 }
    let! conn = Connection.ConnectAsync(options)
    let msg =
      { topic = "T"
        key = ""
        id = Id.New()
        headers = []
        body = Array.zeroCreate 8_000_000 }
    let! failed =
      task {
        try
          do! conn.Send(Publish [ msg ])
          return false
        with _ ->
          return true
      }
    Assert.That(failed, Is.True)
    do! conn.CloseAsync()
    do! server.WaitAsync(TimeSpan.FromSeconds 5.0)
  }

[<Test>]
let ``a SendRequest after the connection closed fails instead of hanging`` () =
  task {
    let listener, port = startListener ()
    let server =
      task {
        try
          let! tcp = listener.AcceptTcpClientAsync()
          use tcp = tcp
          let stream = tcp.GetStream()
          let inbox = ResizeArray<byte>()
          let! hello = readFrame stream inbox MaxPreauthFrame
          do! writeFrame stream { corr = hello.corr; body = Welcome(Version, 0UL, 1_048_576u, 8u, 10_000u) }
        finally
          listener.Stop()
      }
    let options =
      { ConnectionOptions.Default with
          host = "127.0.0.1"
          port = port
          name = "closed-test"
          token = "test" }
    let! conn = Connection.ConnectAsync(options)
    do! server.WaitAsync(TimeSpan.FromSeconds 5.0)
    let! _ = conn.Closed.WaitAsync(TimeSpan.FromSeconds 5.0)
    let! failed =
      task {
        try
          let! _ = conn.Request Ping
          return false
        with _ ->
          return true
      }
    Assert.That(failed, Is.True)
    do! conn.CloseAsync()
  }

[<Test>]
let ``SendRequest racing with connection close does not hang`` () =
  task {
    let listener, port = startListener ()
    let server =
      task {
        try
          let! tcp = listener.AcceptTcpClientAsync()
          use tcp = tcp
          let stream = tcp.GetStream()
          let inbox = ResizeArray<byte>()
          let! hello = readFrame stream inbox MaxPreauthFrame
          do! writeFrame stream { corr = hello.corr; body = Welcome(Version, 0UL, 1_048_576u, 8u, 10_000u) }
        finally
          listener.Stop()
      }
    let options =
      { ConnectionOptions.Default with
          host = "127.0.0.1"
          port = port
          name = "race-test"
          token = "test" }
    let! conn = Connection.ConnectAsync(options)
    do! server.WaitAsync(TimeSpan.FromSeconds 5.0)
    let requests =
      [ for _ in 1..20 ->
          task {
            try
              let! _ = conn.Request Ping
              return false
            with _ ->
              return true
          } ]
    let! results = Task.WhenAll(requests).WaitAsync(TimeSpan.FromSeconds 5.0)
    Assert.That(results |> Array.forall id, Is.True)
    do! conn.CloseAsync()
  }

[<Test>]
let ``a refused declaration is not replayed on reconnect`` () =
  task {
    let listener, port = startListener ()
    let declares = ResizeArray<string>()
    let secondReady = TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously)
    let server =
      task {
        try
          // First connection: refuse Bad and close.
          let first = task {
            let! tcp = listener.AcceptTcpClientAsync()
            use tcp = tcp
            let stream = tcp.GetStream()
            let inbox = ResizeArray<byte>()
            let! hello = readFrame stream inbox MaxPreauthFrame
            do! writeFrame stream { corr = hello.corr; body = Welcome(Version, 0UL, 1_048_576u, 8u, 10_000u) }
            let! f = readFrame stream inbox 1_048_576u
            match f.body with
            | DeclareTopic(name, _, _, _, _) ->
              declares.Add name
              do! writeFrame stream { corr = f.corr; body = Error(Code.Conflict, "exists") }
            | other -> failwithf "expected declare, got %A" other
          }
          let second = task {
            let! tcp = listener.AcceptTcpClientAsync()
            use tcp = tcp
            let stream = tcp.GetStream()
            let inbox = ResizeArray<byte>()
            let! hello = readFrame stream inbox MaxPreauthFrame
            do! writeFrame stream { corr = hello.corr; body = Welcome(Version, 0UL, 1_048_576u, 8u, 10_000u) }
            secondReady.TrySetResult() |> ignore
            try
              while true do
                let! f = readFrame stream inbox 1_048_576u
                match f.body with
                | DeclareTopic(name, _, _, _, _) ->
                  declares.Add name
                  do! writeFrame stream { corr = f.corr; body = Ok }
                | Ping -> do! writeFrame stream { corr = f.corr; body = Pong }
                | Close _ -> do! writeFrame stream { corr = f.corr; body = Close(0us, "") }
                | _ -> ()
            with _ ->
              ()
          }
          do! first.WaitAsync(TimeSpan.FromSeconds 5.0)
          do! second.WaitAsync(TimeSpan.FromSeconds 5.0)
        finally
          listener.Stop()
      }
    let c =
      new ArteriaClient(
        { ClientOptions.Default with
            connection =
              { ConnectionOptions.Default with
                  host = "127.0.0.1"
                  port = port
                  name = "refused-declare-test"
                  token = "test" }
            reconnectMin = TimeSpan.FromMilliseconds 10.0
            reconnectMax = TimeSpan.FromMilliseconds 50.0 }
      )
    do! c.StartAsync(TimeSpan.FromSeconds 5.0)
    let! refused =
      task {
        try
          do! c.DeclareTopicAsync "Bad"
          return false
        with
        | BrokerError(code, _) -> return code = Code.Conflict
      }
    Assert.That(refused, Is.True)
    do! secondReady.Task.WaitAsync(TimeSpan.FromSeconds 5.0)
    let until = DateTime.UtcNow.AddSeconds(5.0)
    while not c.IsConnected && DateTime.UtcNow < until do
      do! Task.Delay 10
    do! c.DeclareTopicAsync "Good"
    do! Task.Delay 100
    Assert.That(List.ofSeq declares = [ "Bad"; "Good" ], Is.True)
    do! c.DisposeAsync()
    do! server.WaitAsync(TimeSpan.FromSeconds 5.0)
  }

[<Test>]
let ``PublishLoop splits batches at max_frame and rejects an oversized message`` () =
  task {
    let listener, port = startListener ()
    let maxFrame = 220u
    let frameSizes = ResizeArray<int>()
    let publishCount = ResizeArray<int>()
    let server =
      task {
        try
          let! tcp = listener.AcceptTcpClientAsync()
          use tcp = tcp
          let stream = tcp.GetStream()
          let inbox = ResizeArray<byte>()
          let! hello = readFrame stream inbox MaxPreauthFrame
          do! writeFrame stream { corr = hello.corr; body = Welcome(Version, 0UL, maxFrame, 16u, 10_000u) }
          let mutable offset = 0UL
          try
            while true do
              let! f = readFrame stream inbox maxFrame
              frameSizes.Add(encode f |> _.Length)
              match f.body with
              | Publish messages ->
                publishCount.Add messages.Length
                let outcomes =
                  [ for _ in messages ->
                      { code = 0us
                        partition = 0us
                        offset = offset } ]
                offset <- offset + uint64 messages.Length
                do! writeFrame stream { corr = f.corr; body = Confirm outcomes }
              | Ping -> do! writeFrame stream { corr = f.corr; body = Pong }
              | Close _ -> do! writeFrame stream { corr = f.corr; body = Close(0us, "") }
              | _ -> ()
          with _ ->
            ()
        finally
          listener.Stop()
      }
    let c =
      new ArteriaClient(
        { ClientOptions.Default with
            connection =
              { ConnectionOptions.Default with
                  host = "127.0.0.1"
                  port = port
                  name = "max-frame-test"
                  token = "test" }
            maxBatch = 100 }
      )
    do! c.StartAsync(TimeSpan.FromSeconds 5.0)
    let body = Encoding.UTF8.GetBytes(String('x', 50))
    let tasks = [ for _ in 1..5 -> c.PublishAsync("T", body) ]
    let! _ = Task.WhenAll(tasks).WaitAsync(TimeSpan.FromSeconds 5.0)
    let! oversizedFailed =
      task {
        try
          let! _ = c.PublishAsync("T", Array.zeroCreate 300)
          return false
        with _ ->
          return true
      }
    Assert.That(oversizedFailed, Is.True)
    Assert.That(frameSizes |> Seq.forall (fun n -> n <= int maxFrame), Is.True)
    Assert.That(publishCount.Count, Is.GreaterThanOrEqualTo 3)
    // The connection stays usable after the local oversized rejection.
    let! _ = c.PublishAsync("T", body)
    Assert.That(c.IsConnected, Is.True)
    do! c.DisposeAsync()
    try do! server.WaitAsync(TimeSpan.FromSeconds 5.0) with _ -> ()
  }

[<Test>]
let ``DisposeAsync unblocks queued PublishAsync callers`` () =
  task {
    let listener, port = startListener ()
    let server =
      task {
        try
          let! tcp = listener.AcceptTcpClientAsync()
          use tcp = tcp
          let stream = tcp.GetStream()
          let inbox = ResizeArray<byte>()
          let! hello = readFrame stream inbox MaxPreauthFrame
          do! writeFrame stream { corr = hello.corr; body = Welcome(Version, 0UL, 1_048_576u, 1u, 10_000u) }
          try
            while true do
              let! f = readFrame stream inbox 1_048_576u
              match f.body with
              | Ping -> do! writeFrame stream { corr = f.corr; body = Pong }
              | Close _ -> do! writeFrame stream { corr = f.corr; body = Close(0us, "") }
              | _ -> ()
          with _ ->
            ()
        finally
          listener.Stop()
      }
    let c =
      new ArteriaClient(
        { ClientOptions.Default with
            connection =
              { ConnectionOptions.Default with
                  host = "127.0.0.1"
                  port = port
                  name = "dispose-test"
                  token = "test" } }
      )
    do! c.StartAsync(TimeSpan.FromSeconds 5.0)
    let body = Encoding.UTF8.GetBytes "queued"
    let tasks =
      [ for _ in 1..10 ->
          task {
            try
              let! _ = c.PublishAsync("T", body)
              return false
            with _ ->
              return true
          } ]
    do! Task.Delay 100
    do! c.DisposeAsync()
    let! results = Task.WhenAll(tasks).WaitAsync(TimeSpan.FromSeconds 5.0)
    Assert.That(results |> Array.forall id, Is.True)
    try do! server.WaitAsync(TimeSpan.FromSeconds 5.0) with _ -> ()
  }

[<Test>]
let ``a stale delivery settlement stays on its originating connection`` () =
  task {
    let listener, port = startListener ()
    let oldSeen = TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously)
    let oldGate = TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously)
    let newSeen = TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously)
    let newGate = TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously)
    let secondReady = TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously)
    let ackedOnSecond = ResizeArray<uint64>()
    let ackReady = TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously)
    let server =
      task {
        try
          let! tcp = listener.AcceptTcpClientAsync()
          let stream = tcp.GetStream()
          let inbox = ResizeArray<byte>()
          let! hello = readFrame stream inbox MaxPreauthFrame
          do! writeFrame stream { corr = hello.corr; body = Welcome(Version, 0UL, 1_048_576u, 8u, 10_000u) }
          let! sub = readFrame stream inbox 1_048_576u
          match sub.body with
          | Subscribe _ -> do! writeFrame stream { corr = sub.corr; body = Ok }
          | other -> failwithf "expected SUBSCRIBE, got %A" other
          let delivery =
            { tag = 1UL
              subscription = "sub"
              topic = "T"
              partition = 0us
              offset = 0UL
              attempt = 1us
              timestampMs = 1UL
              id = Id.New()
              key = ""
              headers = []
              body = Encoding.UTF8.GetBytes "old" }
          do! writeFrame stream { corr = 0u; body = Deliver delivery }
          do! oldSeen.Task.WaitAsync(TimeSpan.FromSeconds 5.0)
          tcp.Close()
          let! tcp2 = listener.AcceptTcpClientAsync()
          use tcp2 = tcp2
          let stream2 = tcp2.GetStream()
          let inbox2 = ResizeArray<byte>()
          let! hello2 = readFrame stream2 inbox2 MaxPreauthFrame
          do! writeFrame stream2 { corr = hello2.corr; body = Welcome(Version, 0UL, 1_048_576u, 8u, 10_000u) }
          let! sub2 = readFrame stream2 inbox2 1_048_576u
          match sub2.body with
          | Subscribe _ -> do! writeFrame stream2 { corr = sub2.corr; body = Ok }
          | other -> failwithf "expected SUBSCRIBE, got %A" other
          do!
            writeFrame
              stream2
              { corr = 0u
                body = Deliver { delivery with id = Id.New(); body = Encoding.UTF8.GetBytes "new" } }
          secondReady.TrySetResult() |> ignore
          try
            while true do
              let! f = readFrame stream2 inbox2 1_048_576u
              match f.body with
              | Ack tags ->
                lock ackedOnSecond (fun () -> ackedOnSecond.AddRange tags)
                if lock ackedOnSecond (fun () -> ackedOnSecond.Contains 1UL) then
                  ackReady.TrySetResult() |> ignore
              | Ping -> do! writeFrame stream2 { corr = f.corr; body = Pong }
              | Close _ -> do! writeFrame stream2 { corr = f.corr; body = Close(0us, "") }
              | _ -> ()
          with _ ->
            ()
        finally
          listener.Stop()
      }
    let c =
      new ArteriaClient(
        { ClientOptions.Default with
            connection =
              { ConnectionOptions.Default with
                  host = "127.0.0.1"
                  port = port
                  name = "stale-tag-test"
                  token = "test" }
            reconnectMin = TimeSpan.FromMilliseconds 10.0
            reconnectMax = TimeSpan.FromMilliseconds 50.0 }
      )
    do! c.StartAsync(TimeSpan.FromSeconds 5.0)
    let handler (d: Delivery) : Task =
      task {
        if Encoding.UTF8.GetString d.body = "old" then
          oldSeen.TrySetResult() |> ignore
          do! oldGate.Task
        else
          newSeen.TrySetResult() |> ignore
          do! newGate.Task
      }
      :> Task
    do! c.SubscribeAsync("sub", 4u, handler)
    do! oldSeen.Task.WaitAsync(TimeSpan.FromSeconds 5.0)
    do! secondReady.Task.WaitAsync(TimeSpan.FromSeconds 5.0)
    do! newSeen.Task.WaitAsync(TimeSpan.FromSeconds 5.0)
    oldGate.TrySetResult() |> ignore
    do! Task.Delay 300
    Assert.That(lock ackedOnSecond (fun () -> ackedOnSecond.Contains 1UL), Is.False)
    newGate.TrySetResult() |> ignore
    do! ackReady.Task.WaitAsync(TimeSpan.FromSeconds 5.0)
    do! c.DisposeAsync()
    try do! server.WaitAsync(TimeSpan.FromSeconds 5.0) with _ -> ()
  }
