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

/// The broker refused a request, or the connection failed.
exception BrokerError of code: Code * text: string

/// What the broker announced in WELCOME.
type Session =
  { maxFrame: uint32
    maxInflight: uint32
    heartbeat: TimeSpan }

/// One TCP connection to the broker. Requests are matched to replies by `corr`; the broker's
/// PINGs are answered, and the connection fails after three heartbeats without any frame.
/// Deliveries and errors the broker sends with `corr` 0 go to `OnDelivery` and `OnError`.
type Connection private (client: TcpClient, stream: NetworkStream, session: Session) =
  let pending = ConcurrentDictionary<uint32, TaskCompletionSource<Body>>()
  let writeLock = new SemaphoreSlim(1, 1)
  let stop = new CancellationTokenSource()
  let closed = TaskCompletionSource<exn>(TaskCreationOptions.RunContinuationsAsynchronously)
  let mutable nextCorr = 0u
  let mutable onDelivery: Delivery -> unit = ignore
  let mutable onError: Code -> string -> unit = fun _ _ -> ()

  let fail (e: exn) =
    if closed.TrySetResult e then
      stop.Cancel()

      for KeyValue(corr, tcs) in pending do
        if pending.TryRemove corr |> fst then tcs.TrySetException e |> ignore

      client.Dispose()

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
      | Deliver d -> onDelivery d
      | Close(code, text) when frame.corr = 0u ->
        fail (BrokerError(LanguagePrimitives.EnumOfValue<uint16, Code> code, $"broker closed the connection: {text}"))
      | body ->
        match pending.TryRemove frame.corr with
        | true, tcs -> tcs.TrySetResult body |> ignore
        | _ ->
          match body with
          | Error(code, text) -> onError code text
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

  member private _.Start() =
    Task.Run(fun () -> readLoop () :> Task) |> ignore

  member _.Session = session

  /// Called on the read loop for every DELIVER; keep it short.
  member _.OnDelivery
    with set (f: Delivery -> unit) = onDelivery <- f

  /// Called for an ERROR with corr 0, such as an ACK of a tag that is no longer in flight.
  member _.OnError
    with set (f: Code -> string -> unit) = onError <- f

  /// Completes with the reason once the connection is gone.
  member _.Closed: Task<exn> = closed.Task

  member _.IsOpen = not closed.Task.IsCompleted

  /// Writes `body` as a request and returns the task for its reply. Awaiting the outer task waits
  /// only until the frame is written; awaiting the inner task waits for the broker's reply. A
  /// caller sends several requests in order by awaiting each outer task before starting the next.
  member _.SendRequest(body: Body) : Task<Task<Body>> =
    task {
      if closed.Task.IsCompleted then raise closed.Task.Result

      let corr =
        match Interlocked.Increment &nextCorr with
        | 0u -> Interlocked.Increment &nextCorr
        | c -> c

      let tcs =
        TaskCompletionSource<Body>(TaskCreationOptions.RunContinuationsAsynchronously)

      pending[corr] <- tcs

      try
        let bytes = encode { corr = corr; body = body }
        do! writeLock.WaitAsync()

        try
          do! stream.WriteAsync(bytes, 0, bytes.Length)
        finally
          writeLock.Release() |> ignore
      with e ->
        pending.TryRemove corr |> ignore
        fail e
        raise e

      return
        task {
          match! tcs.Task with
          | Error(code, text) -> return raise (BrokerError(code, text))
          | reply -> return reply
        }
    }

  /// Sends `body` and waits for the broker's reply. An ERROR reply raises BrokerError.
  member this.Request(body: Body) : Task<Body> =
    task {
      let! reply = this.SendRequest body
      return! reply
    }

  /// Sends `body` with corr 0: the broker answers only if it fails (to `OnError`).
  member _.Send(body: Body) : Task =
    task {
      if closed.Task.IsCompleted then raise closed.Task.Result

      try
        do! write { corr = 0u; body = body }
      with e ->
        fail e
        raise e
    }

  member this.PingAsync() : Task =
    task {
      match! this.Request Ping with
      | Pong -> ()
      | other -> raise (BrokerError(Code.Protocol, $"expected PONG, got {other}"))
    }

  /// Closes the connection, telling the broker first when it can.
  member this.CloseAsync() : Task =
    task {
      if this.IsOpen then
        try
          let! _ = this.Request(Close(0us, "")).WaitAsync(TimeSpan.FromSeconds 5.0)
          ()
        with _ ->
          ()

      fail (BrokerError(Code.Protocol, "connection closed"))
    }

  interface IAsyncDisposable with
    member this.DisposeAsync() = ValueTask(this.CloseAsync())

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
        | Close(code, text) ->
          let code =
            if Enum.IsDefined(typeof<Code>, code) then
              LanguagePrimitives.EnumOfValue<uint16, Code> code
            else
              Code.Protocol

          return raise (BrokerError(code, $"broker closed the connection: {text}"))
        | other -> return raise (BrokerError(Code.Protocol, $"expected WELCOME, got {other}"))
      with e ->
        client.Dispose()
        return raise e
    }
