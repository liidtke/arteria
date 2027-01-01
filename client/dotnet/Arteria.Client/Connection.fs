namespace Arteria

open System
open System.Collections.Concurrent
open System.IO
open System.Net.Security
open System.Net.Sockets
open System.Security.Authentication
open System.Security.Cryptography.X509Certificates
open System.Threading
open System.Threading.Tasks
open Arteria.Wire

type ConnectionOptions =
  { host: string
    port: int
    /// Shown in broker logs.
    name: string
    token: string
    /// Connect with TLS 1.3 (the broker's `[tls]` listener).
    tls: bool
    /// PEM trust anchors for verifying the broker certificate; empty uses the OS trust store.
    caFile: string
    /// Certificate server name when it differs from `host`.
    serverName: string
    connectTimeout: TimeSpan
    /// How long one socket write may block before the connection fails.
    writeTimeout: TimeSpan
    /// How often to send a client PING when the broker disabled heartbeats (WELCOME heartbeat 0).
    /// Zero disables the client watchdog.
    clientHeartbeatInterval: TimeSpan
    /// How long to wait for PONG before failing the connection. Zero uses the interval.
    clientHeartbeatTimeout: TimeSpan }

  static member Default =
    { host = "127.0.0.1"
      port = 5680
      name = "arteria-client"
      token = ""
      tls = false
      caFile = ""
      serverName = ""
      connectTimeout = TimeSpan.FromSeconds 5.0
      writeTimeout = TimeSpan.FromSeconds 10.0
      clientHeartbeatInterval = TimeSpan.FromSeconds 30.0
      clientHeartbeatTimeout = TimeSpan.FromSeconds 10.0 }

module private TlsHelpers =
  let openTlsStream (network: NetworkStream) (options: ConnectionOptions) (cancel: CancellationToken) : Task<Stream> =
    task {
      let targetHost = if String.IsNullOrEmpty options.serverName then options.host else options.serverName
      let sslOptions = SslClientAuthenticationOptions(TargetHost = targetHost, EnabledSslProtocols = SslProtocols.Tls13)
      if not (String.IsNullOrEmpty options.caFile) then
        let roots = X509Certificate2Collection()
        roots.ImportFromPemFile(options.caFile)
        sslOptions.RemoteCertificateValidationCallback <-
          fun _ cert _ errors ->
            if isNull cert || (errors &&& SslPolicyErrors.RemoteCertificateNameMismatch) <> SslPolicyErrors.None then
              false
            else
              use chain = new X509Chain()
              chain.ChainPolicy.TrustMode <- X509ChainTrustMode.CustomRootTrust
              chain.ChainPolicy.RevocationMode <- X509RevocationMode.NoCheck
              chain.ChainPolicy.CustomTrustStore.AddRange(roots)
              use leaf = new X509Certificate2(cert)
              chain.Build(leaf)
      let ssl = new SslStream(network, false)
      try
        do! ssl.AuthenticateAsClientAsync(sslOptions, cancel)
        return ssl :> Stream
      with _ ->
        ssl.Dispose()
        return raise (IOException "TLS handshake with the broker failed")
    }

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
type Connection private (client: TcpClient, stream: Stream, session: Session, writeTimeout: TimeSpan, pingInterval: TimeSpan, pingTimeout: TimeSpan, initial: byte[]) =
  let pending = ConcurrentDictionary<uint32, TaskCompletionSource<Body>>()
  let writeLock = new SemaphoreSlim(1, 1)
  let pingTimeout =
    if pingTimeout > TimeSpan.Zero then pingTimeout
    elif pingInterval > TimeSpan.Zero then pingInterval
    else TimeSpan.FromSeconds 10.0
  let windowSize = max 1 (int session.maxInflight)
  let publishWindow = new SemaphoreSlim(windowSize, windowSize)
  let stop = new CancellationTokenSource()
  let stopToken = stop.Token
  let closed = TaskCompletionSource<exn>(TaskCreationOptions.RunContinuationsAsynchronously)
  let handleLock = obj()
  let mutable disposeRequested = false
  let mutable writeLockDisposed = false
  let mutable publishWindowDisposed = false
  let mutable writeUsers = 0
  let mutable windowUsers = 0
  let mutable nextCorr = 0u
  let mutable onDelivery: Delivery -> unit = ignore
  let mutable onError: Code -> string -> unit = fun _ _ -> ()

  let disposeSemaphoresIfIdle () =
    let mutable disposeWrite = false
    let mutable disposeWindow = false

    lock handleLock (fun () ->
      if disposeRequested then
        if not writeLockDisposed && writeUsers = 0 then
          writeLockDisposed <- true
          disposeWrite <- true

        if not publishWindowDisposed && windowUsers = 0 then
          publishWindowDisposed <- true
          disposeWindow <- true)

    // SemaphoreSlim.Dispose while WaitAsync waiters are pending can leave them incomplete;
    // only dispose once every waiter/user has left.
    if disposeWrite then
      try writeLock.Dispose() with _ -> ()

    if disposeWindow then
      try publishWindow.Dispose() with _ -> ()

  let disposeHandles () =
    let first =
      lock handleLock (fun () ->
        if disposeRequested then
          false
        else
          disposeRequested <- true
          true)

    if first then
      try stop.Dispose() with _ -> ()
      disposeSemaphoresIfIdle ()

  let exitWindow () =
    lock handleLock (fun () -> windowUsers <- windowUsers - 1)
    disposeSemaphoresIfIdle ()

  let fail (e: exn) =
    if closed.TrySetResult e then
      try stop.Cancel() with _ -> ()

      for KeyValue(corr, tcs) in pending do
        if pending.TryRemove corr |> fst then tcs.TrySetException e |> ignore

      try stream.Dispose() with _ -> ()
      try client.Dispose() with _ -> ()
      disposeHandles ()

  let closedError () =
    if closed.Task.IsCompletedSuccessfully then closed.Task.Result
    else BrokerError(Code.Protocol, "connection closed")

  let createTimeout (maximum: TimeSpan) =
    try
      let timeout = CancellationTokenSource.CreateLinkedTokenSource stopToken
      if maximum > TimeSpan.Zero then timeout.CancelAfter maximum
      timeout
    with :? ObjectDisposedException ->
      raise (closedError ())

  let write (frame: Frame) =
    task {
      if closed.Task.IsCompleted then raise closed.Task.Result

      let entered =
        lock handleLock (fun () ->
          if disposeRequested then
            false
          else
            writeUsers <- writeUsers + 1
            true)

      if not entered then raise (closedError ())

      try
        let bytes = encode frame
        use timeout = createTimeout writeTimeout

        try
          try
            do! writeLock.WaitAsync(timeout.Token)

            try
              do! stream.WriteAsync(bytes, 0, bytes.Length, timeout.Token)
            finally
              try writeLock.Release() |> ignore with :? ObjectDisposedException -> ()
          with
          | :? OperationCanceledException when not stopToken.IsCancellationRequested ->
            raise (BrokerError(Code.Protocol, "write timed out"))
          | :? ObjectDisposedException ->
            raise (closedError ())
        with e ->
          fail e
          if stopToken.IsCancellationRequested && not (e :? BrokerError) then
            raise (closedError ())
          else
            raise e
      finally
        lock handleLock (fun () -> writeUsers <- writeUsers - 1)
        disposeSemaphoresIfIdle ()
    }

  let sendPong (corr: uint32) =
    task {
      try
        do! write { corr = corr; body = Pong }
      with _ ->
        // `write` already fails the connection; observe the error so the read loop continues
        // and no background task exception goes unobserved.
        ()
    }
    |> ignore

  let dispatch (frame: Frame) =
    task {
      match frame.body with
      // Answer PONG off the read loop: a blocked write must not stall incoming frames.
      | Ping -> sendPong frame.corr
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
      let initialLength = initial.Length
      let mutable buf = Array.zeroCreate<byte> (max 65536 initialLength)
      if initialLength > 0 then Buffer.BlockCopy(initial, 0, buf, 0, initialLength)
      let mutable start = 0
      let mutable count = initialLength
      let silence = if session.heartbeat > TimeSpan.Zero then session.heartbeat * 3.0 else TimeSpan.Zero

      try
        while not stopToken.IsCancellationRequested do
          match frameLenAt buf start (count - start) session.maxFrame with
          | Some n ->
            let frame = decodeAt buf start n
            start <- start + n
            do! dispatch frame
          | None ->
            if start > 0 then
              let live = count - start
              if live > 0 then Buffer.BlockCopy(buf, start, buf, 0, live)
              start <- 0
              count <- live
            if count = buf.Length then Array.Resize(&buf, buf.Length * 2)
            use timeout = createTimeout silence
            let! got = stream.ReadAsync(buf.AsMemory(count), timeout.Token)
            if got = 0 then raise (BrokerError(Code.Protocol, "broker closed the connection"))
            count <- count + got
      with
      | :? OperationCanceledException when not stopToken.IsCancellationRequested ->
        fail (BrokerError(Code.Protocol, "no frame from the broker in three heartbeats"))
      | e -> fail e
    }

  member private this.PingWatchdog() : Task =
    task {
      let mutable running = true

      while running && not stopToken.IsCancellationRequested do
        try
          do! Task.Delay(pingInterval, stopToken)

          let pingTask =
            task {
              match! this.Request Ping with
              | Pong -> ()
              | other -> return raise (BrokerError(Code.Protocol, $"expected PONG, got {other}"))
            }

          pingTask.ContinueWith(
            (fun (t: Task) ->
              let _ = t.Exception
              ()),
            TaskContinuationOptions.OnlyOnFaulted
          )
          |> ignore

          try
            do! pingTask.WaitAsync(pingTimeout, stopToken)
          with :? TimeoutException ->
            fail (BrokerError(Code.Protocol, $"no PONG from the broker in {pingTimeout}"))
            running <- false
        with
        | :? OperationCanceledException when stopToken.IsCancellationRequested -> running <- false
        | e ->
          fail e
          running <- false
    }

  member private this.Start() =
    Task.Run(fun () -> readLoop () :> Task) |> ignore

    if session.heartbeat <= TimeSpan.Zero && pingInterval > TimeSpan.Zero then
      Task.Run(fun () -> this.PingWatchdog()) |> ignore

  member _.Session = session

  /// Waits for one in-flight publish window permit on this connection.
  member internal _.AcquirePublishPermit(token: CancellationToken) : Task =
    task {
      let entered =
        lock handleLock (fun () ->
          if disposeRequested then
            false
          else
            windowUsers <- windowUsers + 1
            true)

      if not entered then raise (closedError ())

      try
        do! publishWindow.WaitAsync(token)
      with e ->
        exitWindow ()
        raise e
    }

  /// Releases a publish window permit acquired with `AcquirePublishPermit`.
  member internal _.ReleasePublishPermit() : unit =
    try
      try publishWindow.Release() |> ignore with :? ObjectDisposedException -> ()
    finally
      exitWindow ()

  /// Cancelled when this connection fails or closes.
  member internal _.StopToken = stopToken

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

      if closed.Task.IsCompleted then
        let e = closed.Task.Result
        pending.TryRemove corr |> ignore
        tcs.TrySetException e |> ignore
        raise e

      try
        do! write { corr = corr; body = body }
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
        let! stream =
          task {
            if options.tls then
              let! tlsStream = TlsHelpers.openTlsStream (client.GetStream()) options timeout.Token
              return tlsStream
            else
              return client.GetStream() :> Stream
          }
        let hello = encode { corr = 1u; body = Hello(Version, 0UL, options.name, options.token) }
        do! stream.WriteAsync(hello, timeout.Token)

        let buf = Array.zeroCreate<byte> (int MaxPreauthFrame)
        let mutable count = 0
        let mutable frame = None
        let mutable consumed = 0

        while frame.IsNone do
          match frameLen buf count MaxPreauthFrame with
          | Some n ->
            frame <- Some(decodeAt buf 0 n)
            consumed <- n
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

          let trailing = Array.zeroCreate<byte> (count - consumed)
          if trailing.Length > 0 then Buffer.BlockCopy(buf, consumed, trailing, 0, trailing.Length)
          let c =
            new Connection(
              client,
              stream,
              session,
              options.writeTimeout,
              options.clientHeartbeatInterval,
              options.clientHeartbeatTimeout,
              trailing
            )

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
