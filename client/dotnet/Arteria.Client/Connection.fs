namespace Arteria

open System
open System.Collections.Concurrent
open System.Net.Sockets
open System.Threading
open System.Threading.Tasks
open Arteria.Wire

type ConnectionOptions =
  { host: string
    port: int
    /// Shown in broker logs.
    name: string
    token: string
    connectTimeout: TimeSpan }

  static member Default =
    { host = "127.0.0.1"
      port = 5680
      name = "arteria-client"
      token = ""
      connectTimeout = TimeSpan.FromSeconds 5.0 }

/// The broker refused a request, or closed the connection.
exception BrokerError of code: Code * text: string

/// What the broker announced in WELCOME.
type Session =
  { maxFrame: uint32
    maxInflight: uint32
    heartbeat: TimeSpan }

/// One TCP connection to the broker. Requests are matched to replies by `corr`; the broker's
/// PINGs are answered, and the connection fails after three heartbeats without any frame.
type Connection private (client: TcpClient, stream: NetworkStream, session: Session) =
  let pending = ConcurrentDictionary<uint32, TaskCompletionSource<Body>>()
  let writeLock = new SemaphoreSlim(1, 1)
  let stop = new CancellationTokenSource()
  let mutable nextCorr = 0u
  let mutable failure: exn option = None
  let mutable reader: Task = Task.CompletedTask

  let fail (e: exn) =
    if failure.IsNone then failure <- Some e

    for KeyValue(corr, tcs) in pending do
      if pending.TryRemove corr |> fst then tcs.TrySetException e |> ignore

  let write (frame: Frame) =
    task {
      let bytes = encode frame
      do! writeLock.WaitAsync()

      try
        do! stream.WriteAsync(bytes, 0, bytes.Length)
      finally
        writeLock.Release() |> ignore
    }

  let dispatch (frame: Frame) =
    task {
      match frame.body with
      | Ping -> do! write { corr = frame.corr; body = Pong }
      | Close(code, text) when frame.corr = 0u ->
        fail (BrokerError(LanguagePrimitives.EnumOfValue<uint16, Code> code, $"broker closed the connection: {text}"))
      | body ->
        match pending.TryRemove frame.corr with
        | true, tcs -> tcs.TrySetResult body |> ignore
        | _ ->
          match body with
          | Error(code, text) -> fail (BrokerError(code, text))
          | _ -> ()
    }

  let readLoop () =
    task {
      let mutable buf = Array.zeroCreate<byte> 65536
      let mutable count = 0
      let silence = session.heartbeat * 3.0

      try
        while not stop.IsCancellationRequested do
          match frameLen buf count session.maxFrame with
          | Some n ->
            let frame = decodeAt buf 0 n
            Buffer.BlockCopy(buf, n, buf, 0, count - n)
            count <- count - n
            do! dispatch frame
          | None ->
            if count = buf.Length then Array.Resize(&buf, buf.Length * 2)
            use timeout = CancellationTokenSource.CreateLinkedTokenSource stop.Token
            timeout.CancelAfter silence
            let! got = stream.ReadAsync(buf.AsMemory(count), timeout.Token)
            if got = 0 then raise (BrokerError(Code.Protocol, "broker closed the connection"))
            count <- count + got
      with
      | :? OperationCanceledException when not stop.IsCancellationRequested ->
        fail (BrokerError(Code.Protocol, "no frame from the broker in three heartbeats"))
      | e -> fail e
    }

  member private _.Start() = reader <- Task.Run(fun () -> readLoop () :> Task)

  member _.Session = session

  /// Sends `body` and waits for the broker's reply. An ERROR reply raises BrokerError.
  member _.Request(body: Body) : Task<Body> =
    task {
      match failure with
      | Some e -> return raise e
      | None ->
        let corr =
          match Interlocked.Increment &nextCorr with
          | 0u -> Interlocked.Increment &nextCorr
          | c -> c

        let tcs =
          TaskCompletionSource<Body>(TaskCreationOptions.RunContinuationsAsynchronously)

        pending[corr] <- tcs
        do! write { corr = corr; body = body }

        match! tcs.Task with
        | Error(code, text) -> return raise (BrokerError(code, text))
        | reply -> return reply
    }

  /// Sends `body` with corr 0: the broker answers only if it fails.
  member _.Send(body: Body) : Task = write { corr = 0u; body = body }

  member this.PingAsync() : Task =
    task {
      match! this.Request Ping with
      | Pong -> ()
      | other -> raise (BrokerError(Code.Protocol, $"expected PONG, got {other}"))
    }

  member this.CloseAsync() : Task =
    task {
      try
        let! _ = this.Request(Close(0us, "")).WaitAsync(TimeSpan.FromSeconds 5.0)
        ()
      finally
        stop.Cancel()
        client.Dispose()
    }

  interface IAsyncDisposable with
    member this.DisposeAsync() =
      if client.Connected then
        ValueTask(
          task {
            try
              do! this.CloseAsync()
            with _ ->
              ()
          }
        )
      else
        ValueTask.CompletedTask

  /// Connects, sends HELLO and waits for WELCOME.
  static member ConnectAsync(options: ConnectionOptions, ?cancel: CancellationToken) : Task<Connection> =
    let cancel = defaultArg cancel CancellationToken.None

    task {
      let client = new TcpClient(NoDelay = true)

      try
        use timeout = CancellationTokenSource.CreateLinkedTokenSource cancel
        timeout.CancelAfter options.connectTimeout
        do! client.ConnectAsync(options.host, options.port, timeout.Token)
        let stream = client.GetStream()
        let hello = encode { corr = 1u; body = Hello(Version, 0UL, options.name, options.token) }
        do! stream.WriteAsync(hello, timeout.Token)

        let buf = Array.zeroCreate<byte> (int MaxPreauthFrame)
        let mutable count = 0
        let mutable frame = None

        while frame.IsNone do
          match frameLen buf count MaxPreauthFrame with
          | Some n -> frame <- Some(decodeAt buf 0 n)
          | None ->
            let! got = stream.ReadAsync(buf.AsMemory(count), timeout.Token)
            if got = 0 then raise (BrokerError(Code.Protocol, "broker closed the connection during HELLO"))
            count <- count + got

        match frame.Value.body with
        | Welcome(_, _, maxFrame, maxInflight, heartbeatMs) ->
          let session =
            { maxFrame = maxFrame
              maxInflight = maxInflight
              heartbeat = TimeSpan.FromMilliseconds(float heartbeatMs) }

          let c = new Connection(client, stream, session)
          c.Start()
          return c
        | Error(code, text) -> return raise (BrokerError(code, text))
        | other -> return raise (BrokerError(Code.Protocol, $"expected WELCOME, got {other}"))
      with e ->
        client.Dispose()
        return raise e
    }
