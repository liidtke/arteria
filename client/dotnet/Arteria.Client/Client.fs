namespace Arteria

open System
open System.Collections.Concurrent
open System.Collections.Generic
open System.Threading
open System.Threading.Channels
open System.Threading.Tasks
open Arteria.Wire

type ClientOptions =
  { connection: ConnectionOptions
    /// Cluster nodes as "host:port". The client uses one at a time, starting at a random one,
    /// and moves to the next when the connection fails or the node shuts down. Empty: only
    /// `connection.host` and `connection.port`.
    nodes: string list
    /// First delay before reconnecting; it doubles up to `reconnectMax`.
    reconnectMin: TimeSpan
    reconnectMax: TimeSpan
    /// Messages per PUBLISH frame when publishes queue up.
    maxBatch: int
    /// Called with what the client does on its own: reconnects, errors the broker sent with corr 0.
    log: string -> unit }

  static member Default =
    { connection = ConnectionOptions.Default
      nodes = []
      reconnectMin = TimeSpan.FromMilliseconds 200.0
      reconnectMax = TimeSpan.FromSeconds 10.0
      maxBatch = 256
      log = ignore }

module Nodes =
  /// Parses "host:port" (the port after the last colon).
  let parse (node: string) : string * int =
    let i = node.LastIndexOf ':'
    let ok, port = if i > 0 then Int32.TryParse(node.Substring(i + 1)) else (false, 0)

    if ok && port > 0 && port < 65536 then
      node.Substring(0, i), port
    else
      invalidArg (nameof node) $"node '{node}' must be host:port"

  /// The addresses `options` connects to.
  let ofOptions (options: ClientOptions) : (string * int) list =
    if options.nodes.IsEmpty then
      [ options.connection.host, options.connection.port ]
    else
      options.nodes |> List.map parse

/// Raise from a `SubscribeAsync` handler to dead-letter the message instead of retrying it.
exception DeadLetter of reason: string

type private PendingPublish =
  { message: Message
    reply: TaskCompletionSource<Outcome> }

type private Consumer =
  { subscription: string
    credit: uint32
    onDelivery: Delivery -> unit }

type private AckItem =
  { connection: Connection
    tag: uint64
    sent: TaskCompletionSource }

/// A connection to the broker that comes back after failures. Declares and consumers are
/// replayed on every new connection. Publishes are batched into PUBLISH frames and pipelined up
/// to the broker's `max_inflight`, so concurrent `PublishAsync` calls share one broker fsync.
///
/// While the broker is unreachable, `PublishAsync` fails at once with BrokerError, so a caller
/// with an outbox can store the message; it does not wait for the reconnect.
type ArteriaClient(options: ClientOptions) =
  let stop = new CancellationTokenSource()
  let declares = List<Body>()
  let consumers = ConcurrentDictionary<string, Consumer>()
  let queue = Channel.CreateUnbounded<PendingPublish>(UnboundedChannelOptions(SingleReader = true))
  let ackQueue = Channel.CreateUnbounded<AckItem>(UnboundedChannelOptions(SingleReader = true))
  let ackLinger = TimeSpan.FromMilliseconds 1.0
  let maxAckBatch = 1024
  let firstConnect = TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously)
  let mutable current: Connection option = None
  let mutable window: SemaphoreSlim = new SemaphoreSlim(256, 256)
  let mutable loops: Task list = []

  let log = options.log

  let connected () =
    match current with
    | Some c when c.IsOpen -> c
    | _ -> raise (BrokerError(Code.Protocol, "not connected to the broker"))

  let route (d: Delivery) =
    match consumers.TryGetValue d.subscription with
    | true, c -> c.onDelivery d
    | _ -> ()

  let attach (c: Connection) (consumer: Consumer) =
    task {
      let! _ = c.Request(Subscribe(consumer.subscription, consumer.credit))
      ()
    }

  let setUp (c: Connection) =
    task {
      c.OnDelivery <- route
      c.OnError <- fun code text -> log $"broker error {code}: {text}"

      let replay = lock declares (fun () -> List.ofSeq declares)

      for d in replay do
        let! _ = c.Request d
        ()

      for consumer in consumers.Values do
        do! attach c consumer

      window <- new SemaphoreSlim(int c.Session.maxInflight, int c.Session.maxInflight)
      current <- Some c
    }

  let nodes = Nodes.ofOptions options |> Array.ofList

  let connectLoop () =
    task {
      let mutable delay = options.reconnectMin
      // Start at a random node so clients spread over a cluster; after a failure, the next one.
      let mutable at = Random.Shared.Next nodes.Length
      let mutable failed = 0

      while not stop.IsCancellationRequested do
        let host, port = nodes[at % nodes.Length]

        try
          let! c = Connection.ConnectAsync({ options.connection with host = host; port = port }, stop.Token)

          try
            do! setUp c
          with e ->
            do! c.CloseAsync()
            raise e

          firstConnect.TrySetResult() |> ignore
          log $"connected to {host}:{port}"
          delay <- options.reconnectMin
          failed <- 0
          let! why = c.Closed
          current <- None
          at <- at + 1

          if not stop.IsCancellationRequested then
            log $"connection to {host}:{port} lost: {why.Message}"
        with
        | :? OperationCanceledException when stop.IsCancellationRequested -> ()
        | e ->
          log $"cannot connect to {host}:{port}: {e.Message}"
          at <- at + 1
          failed <- failed + 1

          // Every node failed once in a row: wait before the next round.
          if failed >= nodes.Length then
            failed <- 0

            try
              do! Task.Delay(delay, stop.Token)
            with :? OperationCanceledException ->
              ()

            delay <- min options.reconnectMax (delay * 2.0)
    }

  let failAll (batch: PendingPublish list) (e: exn) =
    for p in batch do
      p.reply.TrySetException e |> ignore

  let awaitConfirm (batch: PendingPublish list) (reply: Task<Body>) =
    task {
      try
        let! body = reply

        match body with
        | Confirm outcomes when outcomes.Length = batch.Length ->
          for p, o in List.zip batch outcomes do
            if o.code = 0us then
              p.reply.TrySetResult o |> ignore
            else
              let code = LanguagePrimitives.EnumOfValue<uint16, Code> o.code
              p.reply.TrySetException(BrokerError(code, $"publish to {p.message.topic} refused")) |> ignore
        | other -> failAll batch (BrokerError(Code.Protocol, $"expected CONFIRM, got {other}"))
      with e ->
        failAll batch e
    }

  /// Takes queued publishes in batches and sends each batch without waiting for the previous
  /// confirm; the window (`max_inflight`) bounds how many are out.
  let publishLoop () =
    task {
      try
        while not stop.IsCancellationRequested do
          let! first = queue.Reader.ReadAsync(stop.Token)
          let batch = List<PendingPublish>([ first ])
          let mutable more = Unchecked.defaultof<PendingPublish>

          while batch.Count < options.maxBatch && queue.Reader.TryRead(&more) do
            batch.Add more

          let sent = List.ofSeq batch

          try
            let c = connected ()
            let! reply = c.SendRequest(Publish(sent |> List.map _.message))
            awaitConfirm sent reply |> ignore
          with e ->
            failAll sent e
      with :? OperationCanceledException ->
        ()
    }

  /// Drains ACKs briefly and sends them together as multi-tag ACK frames, one per connection.
  let ackLoop () =
    task {
      try
        while not stop.IsCancellationRequested do
          let! first = ackQueue.Reader.ReadAsync(stop.Token)
          // Let handlers that finish together share one frame.
          do! Task.Delay(ackLinger, stop.Token)
          let items = ResizeArray<AckItem>([ first ])
          let mutable item = Unchecked.defaultof<AckItem>
          while items.Count < maxAckBatch && ackQueue.Reader.TryRead(&item) do
            items.Add item
          let groups = Dictionary<Connection, ResizeArray<AckItem>>()
          for it in items do
            let group =
              match groups.TryGetValue it.connection with
              | true, g -> g
              | _ ->
                let g = ResizeArray<AckItem>()
                groups[it.connection] <- g
                g
            group.Add it
          for KeyValue(conn, group) in groups do
            if not conn.IsOpen then
              let e = BrokerError(Code.Protocol, "connection closed")
              for a in group do a.sent.TrySetException e |> ignore
            else
              try
                let tags = group |> Seq.map (fun a -> a.tag) |> Seq.toList
                do! conn.Send(Ack tags)
                for a in group do a.sent.TrySetResult() |> ignore
              with e ->
                for a in group do a.sent.TrySetException e |> ignore
      with
      | :? OperationCanceledException -> ()
      | e -> log $"cannot send acks: {e.Message}"
      let mutable left = Unchecked.defaultof<AckItem>
      while ackQueue.Reader.TryRead(&left) do
        left.sent.TrySetCanceled() |> ignore
    }

  /// Starts connecting and waits for the first connection, up to `timeout`. The client keeps
  /// reconnecting in the background either way.
  member _.StartAsync(?timeout: TimeSpan) : Task =
    task {
      if loops.IsEmpty then
        loops <-
          [ Task.Run(fun () -> connectLoop () :> Task)
            Task.Run(fun () -> publishLoop () :> Task)
            Task.Run(fun () -> ackLoop () :> Task) ]

      let wait = defaultArg timeout (TimeSpan.FromSeconds 10.0)

      try
        do! firstConnect.Task.WaitAsync(wait)
      with :? TimeoutException ->
        raise (BrokerError(Code.Protocol, $"broker at {options.connection.host}:{options.connection.port} not reachable in {wait}"))
    }

  member _.IsConnected =
    match current with
    | Some c -> c.IsOpen
    | None -> false

  member private _.Declare(body: Body) =
    task {
      lock declares (fun () -> if not (declares.Contains body) then declares.Add body)
      let! _ = (connected ()).Request body
      ()
    }

  /// Creates topic `name` if missing; `0` takes the broker default.
  member this.DeclareTopicAsync(name: string) : Task =
    this.Declare(DeclareTopic(name, 0us, 0UL, 0UL, 0UL))

  /// Creates topic `name` if missing; `0` partitions takes the broker default.
  member this.DeclareTopicAsync(name: string, partitions: uint16) : Task =
    this.Declare(DeclareTopic(name, partitions, 0UL, 0UL, 0UL))

  /// Creates topic `name` if missing with explicit limits; `0` takes the broker default. `minAgeMs`
  /// keeps sealed segments for replay after every subscription ACKed them.
  member this.DeclareTopicAsync(name: string, partitions: uint16, maxBytes: uint64, maxAgeMs: uint64, minAgeMs: uint64) : Task =
    this.Declare(DeclareTopic(name, partitions, maxBytes, maxAgeMs, minAgeMs))

  member this.DeclareSubscriptionAsync(name: string, topics: string list, ?mode: Mode, ?retry: Retry) : Task =
    this.Declare(DeclareSubscription(name, List.sort topics, defaultArg mode Mode.Shared, defaultArg retry Retry.Default))

  /// Declares subscription `name` from any string sequence (C#-friendly overload).
  member this.DeclareSubscriptionAsync(name: string, topics: IEnumerable<string>, mode: Mode, retry: Retry) : Task =
    let sorted = topics |> Seq.sort |> List.ofSeq
    this.Declare(DeclareSubscription(name, sorted, mode, retry))

  /// Declares a shared subscription with the default retry policy (C#-friendly overload).
  member this.DeclareSubscriptionAsync(name: string, topics: IEnumerable<string>) : Task =
    this.DeclareSubscriptionAsync(name, topics, Mode.Shared, Retry.Default)

  /// Publishes `message` and returns once the broker stored it durably. A refusal raises
  /// BrokerError with the broker's code.
  member _.PublishAsync(message: Message) : Task<Outcome> =
    task {
      connected () |> ignore
      let w = window
      do! w.WaitAsync()

      try
        let reply = TaskCompletionSource<Outcome>(TaskCreationOptions.RunContinuationsAsynchronously)

        if not (queue.Writer.TryWrite { message = message; reply = reply }) then
          raise (BrokerError(Code.ShuttingDown, "client is stopping"))

        return! reply.Task
      finally
        w.Release() |> ignore
    }

  member this.PublishAsync(topic: string, body: byte[], ?key: string, ?headers: Header list, ?id: Id) : Task<Outcome> =
    this.PublishAsync
      { topic = topic
        key = defaultArg key ""
        id = defaultArg id (Id.New())
        headers = defaultArg headers []
        body = body }

  /// Publishes an explicit ordered batch in one or more PUBLISH frames and returns the broker's
  /// outcomes in message order; a refused message has a non-zero `code` in its outcome.
  member this.PublishBatchAsync(messages: Message seq) : Task<Outcome list> =
    let all = List.ofSeq messages

    task {
      if all.IsEmpty then
        return []
      else
        let maxBatch = max 1 options.maxBatch
        let results = ResizeArray<Outcome>()

        let mutable offset = 0
        while offset < all.Length do
          let c = connected ()
          let chunkSize = max 1 (min maxBatch (int c.Session.maxInflight))
          let chunk = all |> List.skip offset |> List.truncate chunkSize
          let w = window
          let mutable permits = 0

          try
            for _ in chunk do
              do! w.WaitAsync()
              permits <- permits + 1

            let c = connected ()
            let! reply = c.Request(Publish chunk)

            match reply with
            | Confirm outcomes when outcomes.Length = chunk.Length ->
              for o in outcomes do
                results.Add o
            | other -> raise (BrokerError(Code.Protocol, $"expected CONFIRM, got {other}"))
          finally
            for _ in 1 .. permits do
              w.Release() |> ignore

          offset <- offset + chunk.Length

        return List.ofSeq results
    }

  /// Receives deliveries of `subscription` with `onDelivery`, called on the connection's read
  /// loop. The caller acks or nacks each tag. Survives reconnects; tags of a lost connection are
  /// no longer valid and the broker sends those messages again.
  member _.Consume(subscription: string, credit: uint32, onDelivery: Delivery -> unit) : Task =
    task {
      let consumer =
        { subscription = subscription
          credit = credit
          onDelivery = onDelivery }

      consumers[subscription] <- consumer

      match current with
      | Some c when c.IsOpen -> do! attach c consumer
      | _ -> ()
    }

  member _.StopConsuming(subscription: string) : Task =
    task {
      consumers.TryRemove subscription |> ignore

      match current with
      | Some c when c.IsOpen ->
        let! _ = c.Request(Unsubscribe subscription)
        ()
      | _ -> ()
    }

  /// Acks without waiting for a broker reply; acks completing together share one ACK frame.
  /// A broker refusal goes to `options.log`.
  member _.AckAsync(tag: uint64) : Task =
    task {
      let c = connected ()
      let sent = TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously)
      if not (ackQueue.Writer.TryWrite { connection = c; tag = tag; sent = sent }) then
        raise (BrokerError(Code.ShuttingDown, "client is stopping"))
      return! sent.Task
    }

  member _.NackAsync(tag: uint64, dead: bool, reason: string, ?delay: TimeSpan) : Task =
    let delayMs =
      match delay with
      | Some d -> uint32 (max 0.0 d.TotalMilliseconds)
      | None -> 0u

    let reasonText = if reason.Length > 1000 then reason.Substring(0, 1000) else reason
    (connected ()).Send(Nack(tag, (if dead then Action.Dead else Action.Retry), delayMs, reasonText))

  member _.ExtendAsync(tag: uint64, lease: TimeSpan) : Task =
    (connected ()).Send(Extend(tag, uint32 lease.TotalMilliseconds))

  /// Runs `handler` for every delivery, up to `credit` at a time. Success acks; DeadLetter
  /// dead-letters; any other exception nacks for a retry with the exception message.
  member this.SubscribeAsync(subscription: string, credit: uint32, handler: Delivery -> Task) : Task =
    let run (d: Delivery) =
      task {
        try
          try
            do! handler d
            do! this.AckAsync d.tag
          with
          | DeadLetter reason -> do! this.NackAsync(d.tag, true, reason)
          | e -> do! this.NackAsync(d.tag, false, e.Message)
        with e ->
          log $"cannot settle delivery {d.tag}: {e.Message}"
      }

    this.Consume(subscription, credit, fun d -> Task.Run(fun () -> run d :> Task) |> ignore)

  member _.DisposeAsync() : ValueTask =
    ValueTask(
      task {
        stop.Cancel()
        queue.Writer.TryComplete() |> ignore
        ackQueue.Writer.TryComplete() |> ignore

        match current with
        | Some c -> do! c.CloseAsync()
        | None -> ()

        try
          do! Task.WhenAll(loops)
        with _ ->
          ()

        let mutable left = Unchecked.defaultof<AckItem>
        while ackQueue.Reader.TryRead(&left) do
          left.sent.TrySetCanceled() |> ignore
      }
    )

  interface IAsyncDisposable with
    member this.DisposeAsync() = this.DisposeAsync()
