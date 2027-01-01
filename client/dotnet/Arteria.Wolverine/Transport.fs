/// Wolverine transport for Arteria. `UseArteria` routes every message type the app does not
/// handle itself to an Arteria topic named after the type, and listens on the app's
/// subscription (`ServiceName`), bound to the topics of every type it handles. Additional named
/// subscriptions with their own credit, mode and retry policy can be added with
/// `ArteriaSettings.AddSubscription` and take the message types listed in their `MessageTypes`.
/// All instances of an app share the same subscription names, so each message reaches one of
/// them.
namespace Arteria.Wolverine

open System
open System.Collections.Concurrent
open System.Collections.Generic
open System.Runtime.CompilerServices
open System.Text
open System.Threading
open System.Threading.Tasks
open Arteria
open Arteria.Wire
open Wolverine
open Wolverine.Configuration
open Wolverine.Runtime
open Wolverine.Runtime.Routing
open Wolverine.Transports
open Wolverine.Transports.Sending
open Wolverine.Util

/// Settings for one additional named subscription. Unset `Credit`, `Mode` and `Retry` inherit
/// the transport-wide values from `ArteriaSettings`.
type ArteriaSubscriptionSettings() =
  let mutable credit = 0u
  let mutable hasCredit = false
  let mutable mode = Mode.Shared
  let mutable hasMode = false
  let mutable retry = Retry.Default
  let mutable hasRetry = false

  /// Deliveries this subscription may have unacked at once.
  member _.Credit
    with get () = credit
    and set (value: uint32) =
      credit <- value
      hasCredit <- true

  member _.Mode
    with get () = mode
    and set (value: Mode) =
      mode <- value
      hasMode <- true

  member _.Retry
    with get () = retry
    and set (value: Retry) =
      retry <- value
      hasRetry <- true

  /// Message types bound to this subscription. A handled type not listed in any additional
  /// subscription goes to the default subscription (`ArteriaSettings.SubscriptionName`).
  member val MessageTypes = ResizeArray<Type>() with get

  /// Message topics bound to this subscription. Useful when one message type (for example a
  /// shared CDC change DTO) maps to several topics sharded across subscriptions.
  member val Topics = ResizeArray<string>() with get

  member internal _.Resolve(defaultCredit: uint32, defaultMode: Mode, defaultRetry: Retry) =
    ((if hasCredit then credit else defaultCredit),
     (if hasMode then mode else defaultMode),
     (if hasRetry then retry else defaultRetry))

/// How the transport connects and consumes.
type ArteriaSettings() =
  let subscriptions = ConcurrentDictionary<string, ArteriaSubscriptionSettings>()
  let topicTypes = Dictionary<string, Type>(StringComparer.Ordinal)
  let typeTopics = Dictionary<Type, ResizeArray<string>>()
  let mapLock = obj()

  member val Client = ClientOptions.Default with get, set
  /// The app's default subscription; empty takes `WolverineOptions.ServiceName`. Handled message
  /// types not listed in an additional subscription are bound to it.
  member val SubscriptionName = "" with get, set
  /// Deliveries the default subscription may have unacked at once; additional subscriptions
  /// inherit it unless they set their own.
  member val Credit = 64u with get, set
  /// Mode of the default subscription; additional subscriptions inherit it unless they set their own.
  member val Mode = Mode.Shared with get, set
  /// Retry policy of the default subscription; additional subscriptions inherit it unless they
  /// set their own.
  member val Retry = Retry.Default with get, set
  /// Partitions for topics this app declares (`0`: the broker default).
  member val Partitions = 0us with get, set
  /// When Wolverine gives up on a message (its default is at the first exception), send it back
  /// to the broker for a retry under `Retry` instead of dead-lettering it; the broker
  /// dead-letters it after `max_attempts`. Raising `Arteria.DeadLetter` always dead-letters.
  member val RetryInBroker = true with get, set
  /// How long startup waits for the first connection.
  member val ConnectTimeout = TimeSpan.FromSeconds 10.0 with get, set
  /// Maximum concurrent topic declarations while a listener starts.
  member val DeclarationConcurrency = 16 with get, set
  /// Maximum time shutdown waits for in-flight deliveries to settle.
  member val ShutdownTimeout = TimeSpan.FromSeconds 30.0 with get, set
  /// Optional incoming delivery transform, run before the envelope is mapped and dispatched:
  /// applications can hydrate CDC `ref` payloads or rewrite headers here. The default returns
  /// the delivery unchanged.
  member val TransformDelivery: Func<Delivery, Task<Delivery>> =
    Func<Delivery, Task<Delivery>>(fun d -> Task.FromResult d)
    with get, set

  /// Adds a named subscription and returns its settings. Each subscription is its own broker
  /// subscription with its own credit, retry policy, mode and dead-letter topic, and consumes the
  /// message types added to its `MessageTypes` on the transport's single connection.
  member _.AddSubscription(name: string) : ArteriaSubscriptionSettings =
    if String.IsNullOrWhiteSpace name then
      invalidArg (nameof name) "a subscription name is required"

    subscriptions.GetOrAdd(name, fun _ -> ArteriaSubscriptionSettings())

  /// Adds a named subscription and configures its settings.
  member this.AddSubscription(name: string, configure: Action<ArteriaSubscriptionSettings>) : ArteriaSubscriptionSettings =
    if isNull configure then nullArg (nameof configure)
    let settings = this.AddSubscription name
    configure.Invoke settings
    settings

  member internal _.NamedSubscriptions = subscriptions

  member internal this.ResolveSubscription(name: string) : uint32 * Mode * Retry =
    match subscriptions.TryGetValue name with
    | true, settings -> settings.Resolve(this.Credit, this.Mode, this.Retry)
    | _ -> (this.Credit, this.Mode, this.Retry)

  /// Add a topic mapping for a message type. Additive so several topics (tables) sharing one
  /// DTO type keep all of their listener bindings; a single mapping behaves as before.
  member _.MapTypeToTopic(messageType: Type, topic: string) =
    if isNull messageType then nullArg (nameof messageType)

    if String.IsNullOrWhiteSpace topic then invalidArg (nameof topic) "a topic name is required"

    lock mapLock (fun () ->
      match typeTopics.TryGetValue messageType with
      | true, topics ->
        if not (topics.Contains topic) then topics.Add topic
      | _ -> typeTopics[messageType] <- ResizeArray<string>([ topic ]))

  member this.MapTypeToTopic<'T>(topic: string) = this.MapTypeToTopic(typeof<'T>, topic)

  /// Declare the CLR type dispatched for deliveries arriving on `topic`.
  member _.MapTopicToType(topic: string, messageType: Type) =
    if String.IsNullOrWhiteSpace topic then invalidArg (nameof topic) "a topic name is required"

    if isNull messageType then nullArg (nameof messageType)
    lock mapLock (fun () -> topicTypes[topic] <- messageType)

  member this.MapTopicToType<'T>(topic: string) = this.MapTopicToType(topic, typeof<'T>)

  /// Route deliveries on `topic` to a named subscription.
  member this.MapTopicToSubscription(topic: string, subscription: string) =
    if String.IsNullOrWhiteSpace topic then invalidArg (nameof topic) "a topic name is required"

    if String.IsNullOrWhiteSpace subscription then
      invalidArg (nameof subscription) "a subscription name is required"

    let settings = this.AddSubscription subscription

    lock mapLock (fun () ->
      if not (settings.Topics.Contains topic) then settings.Topics.Add topic)

  member internal _.GetTypeTopics(messageType: Type) : string list =
    lock mapLock (fun () ->
      match typeTopics.TryGetValue messageType with
      | true, topics -> List.ofSeq topics
      | _ -> [])

  member internal _.TryGetTopicType(topic: string) : Type option =
    lock mapLock (fun () ->
      match topicTypes.TryGetValue topic with
      | true, t -> Some t
      | _ -> None)

module Naming =
  /// The Arteria topic for a Wolverine message type name: characters a topic name may not hold
  /// become `_`, and a name may not start with `.`.
  let topicFor (messageTypeName: string) =
    let chars =
      messageTypeName.ToCharArray()
      |> Array.map (fun c -> if Char.IsAsciiLetterOrDigit c || c = '.' || c = '_' || c = '-' then c else '_')

    let s = String(chars)
    let s = if s.StartsWith "." then "_" + s.Substring 1 else s
    if s.Length > 200 then s.Substring(0, 200) else s

  let topicForType (t: Type) = topicFor (t.ToMessageTypeName())

/// A delivery transform or handler can settle a delivery directly by throwing these.
type DeliveryAckException() =
  inherit Exception("ack without dispatch")

type DeliveryRetryException(reason: string) =
  inherit Exception(reason)

type DeliveryDeadLetterException(reason: string) =
  inherit Exception(reason)

/// Outgoing envelope headers, collected for a PUBLISH.
type OutgoingHeaders() =
  member val Items = List<Header>() with get

/// Maps Wolverine envelope fields to Arteria headers and back.
type ArteriaMapper(endpoint: Endpoint) =
  inherit EnvelopeMapper<Delivery, OutgoingHeaders>(endpoint)

  override _.writeOutgoingHeader(outgoing, key, value) =
    if not (isNull value) then outgoing.Items.Add { key = key; value = value }

  override _.tryReadIncomingHeader(incoming, key, value) =
    match incoming.headers |> List.tryFind (fun h -> h.key = key) with
    | Some h ->
      value <- h.value
      true
    | None ->
      value <- null
      false

  override _.writeIncomingHeaders(incoming, envelope) =
    for h in incoming.headers do
      envelope.Headers[h.key] <- h.value

/// An envelope received from Arteria, carrying its delivery tag and originating connection.
type ArteriaEnvelope(tag: uint64, connection: Connection) =
  inherit Envelope()
  new(tag: uint64) = ArteriaEnvelope(tag, Unchecked.defaultof<Connection>)
  member _.Tag = tag
  member _.Connection = connection

[<AbstractClass>]
type ArteriaEndpoint(uri: Uri, role: EndpointRole) =
  inherit Endpoint(uri, role)

  override _.supportsMode(mode) =
    mode = EndpointMode.Inline || mode = EndpointMode.BufferedInMemory

/// The transport: topics to send to, the app's subscription, and one client for both.
type ArteriaTransport() =
  inherit TransportBase<ArteriaEndpoint>("arteria", "Arteria", [||])
  let topics = ConcurrentDictionary<string, ArteriaTopic>()
  let subscriptions = ConcurrentDictionary<string, ArteriaSubscription>()
  let listeners = ConcurrentDictionary<ArteriaListener, byte>()
  let mutable client: ArteriaClient option = None
  let mutable disposed = 0

  member val Settings: ArteriaSettings = ArteriaSettings() with get

  member this.Client: ArteriaClient =
    match client with
    | Some c -> c
    | None ->
      lock this (fun () ->
        match client with
        | Some c -> c
        | None ->
          let c = new ArteriaClient(this.Settings.Client)
          client <- Some c
          c)

  member this.Topic(name: string) : ArteriaTopic = topics.GetOrAdd(name, fun n -> ArteriaTopic(this, n))

  member this.Subscription(name: string) : ArteriaSubscription =
    subscriptions.GetOrAdd(name, fun n -> ArteriaSubscription(this, n))

  member internal _.TrackListener(listener: ArteriaListener) = listeners.TryAdd(listener, 0uy) |> ignore

  member internal _.UntrackListener(listener: ArteriaListener) =
    listeners.TryRemove listener |> ignore

  override this.InitializeAsync(runtime) =
    ValueTask(
      task {
        if String.IsNullOrEmpty this.Settings.SubscriptionName then
          this.Settings.SubscriptionName <- Naming.topicFor runtime.Options.ServiceName

        do! this.Client.StartAsync(this.Settings.ConnectTimeout)
      }
      :> Task
    )

  override _.TryBuildBrokerUsage(description) =
    description <- Unchecked.defaultof<_>
    false

  override _.endpoints() =
    Seq.append (topics.Values |> Seq.cast<ArteriaEndpoint>) (subscriptions.Values |> Seq.cast<ArteriaEndpoint>)

  override this.findEndpointByUri(uri) =
    let name = uri.Segments |> Array.last |> fun s -> s.Trim('/')

    match uri.Host with
    | "subscription" -> this.Subscription name :> ArteriaEndpoint
    | _ -> this.Topic name :> ArteriaEndpoint

  interface IAsyncDisposable with
    member this.DisposeAsync() =
      ValueTask(
        task {
          if Interlocked.Exchange(&disposed, 1) = 0 then
            for KeyValue(listener, _) in listeners do
              try
                do! listener.StopAsync()
              with _ ->
                ()

            match client with
            | Some c -> do! c.DisposeAsync().AsTask()
            | None -> ()
        }
      )

/// A subscription endpoint: bound to the topics of the message types assigned to it.
and ArteriaSubscription(transport: ArteriaTransport, name: string) as this =
  inherit ArteriaEndpoint(Uri($"arteria://subscription/{name}"), EndpointRole.Application)

  do
    this.BrokerRole <- "subscription"
    this.EndpointName <- name
    // Inline: the listener is the channel each message settles on, so acks follow the handler
    // and a failure reaches ISupportDeadLetterQueue here instead of Wolverine's own storage.
    // Parallelism comes from the subscription's credit.
    this.Mode <- EndpointMode.Inline

  member val Topics: SortedSet<string> = SortedSet<string>(StringComparer.Ordinal) with get
  member _.SubscriptionName: string = name
  member _.ResolvedSettings: uint32 * Mode * Retry = transport.Settings.ResolveSubscription name

  override this.BuildListenerAsync(_, receiver) =
    ValueTask<IListener>(
      task {
        let l = ArteriaListener(this, transport, receiver)
        transport.TrackListener l
        do! l.StartAsync()
        return l :> IListener
      }
    )

  override _.CreateSender(_) =
    raise (NotSupportedException "send to an Arteria topic, not to a subscription")

/// Sends to one Arteria topic. Publishes wait for the broker's confirm, so a failure reaches
/// Wolverine's sending failure policies (and an application outbox).
and ArteriaTopic(transport: ArteriaTransport, name: string) as this =
  inherit ArteriaEndpoint(Uri($"arteria://topic/{name}"), EndpointRole.Application)
  let mutable declared = false
  let mutable mapper: ArteriaMapper option = None

  do
    this.BrokerRole <- "topic"
    this.EndpointName <- name
    // Inline: a send waits for the broker's confirm, and a failure reaches the sending failure
    // policies (an application outbox) instead of an in-memory retry buffer lost on restart.
    this.Mode <- EndpointMode.Inline

  member _.TopicName = name

  member private _.Mapper =
    match mapper with
    | Some m -> m
    | None ->
      let m = ArteriaMapper(this)
      mapper <- Some m
      m

  override _.BuildListenerAsync(_, _) =
    raise (NotSupportedException "Arteria topics are not listened to directly; use the subscription")

  override this.CreateSender(_) = this :> ISender

  interface ISender with
    member _.SupportsNativeScheduledSend = false
    member _.Destination = this.Uri

    member _.PingAsync() = Task.FromResult transport.Client.IsConnected

    member this.SendAsync(envelope: Envelope) =
      ValueTask(
        task {
          let client = transport.Client

          if not declared then
            do! client.DeclareTopicAsync(name, transport.Settings.Partitions)
            declared <- true

          let headers = OutgoingHeaders()
          this.Mapper.MapEnvelopeToOutgoing(envelope, headers)
          let! data = envelope.GetDataAsync()

          let! _ =
            client.PublishAsync
              { topic = name
                key = (if isNull envelope.PartitionKey then "" else envelope.PartitionKey)
                id = Id.OfGuid envelope.Id
                headers = List.ofSeq headers.Items
                body = data }

          ()
        }
        :> Task
      )

/// Receives one subscription and settles deliveries as Wolverine finishes them.
and ArteriaListener(endpoint: ArteriaSubscription, transport: ArteriaTransport, receiver: IReceiver) as this =
  let mapper = ArteriaMapper(endpoint)
  let lifecycle = obj()
  let mutable accepting = true
  let mutable inFlight = 0
  let mutable drained: TaskCompletionSource option = None
  let mutable stopTask: Task option = None
  let mutable settlementsBlocked = false

  let toEnvelope (connection: Connection) (d: Delivery) =
    let e = ArteriaEnvelope(d.tag, connection)
    mapper.MapIncomingToEnvelope(e, d)
    e.Data <- d.body
    e.Destination <- endpoint.Uri

    match transport.Settings.TryGetTopicType d.topic with
    | Some messageType -> e.SetMessageType messageType
    | None ->
      if String.IsNullOrEmpty e.MessageType then
        match d.headers |> List.tryFind (fun h -> h.key = "type") with
        | Some h -> e.MessageType <- h.value
        | None -> ()

    e

  let settleBestEffort (settle: unit -> Task) =
    task {
      let mutable started: Task option = None

      lock lifecycle (fun () ->
        if not settlementsBlocked then
          try
            started <- Some(settle ())
          with _ ->
            ())

      match started with
      | Some t ->
        try
          do! t
        with _ ->
          ()
      | None -> ()
    }

  let waitWith (timeout: TimeSpan) (cancellationToken: CancellationToken) (t: Task) =
    if timeout = Timeout.InfiniteTimeSpan then
      t.WaitAsync(cancellationToken)
    else
      t.WaitAsync(timeout, cancellationToken)

  let stopCore (timeout: TimeSpan) (cancellationToken: CancellationToken) =
    task {
      let settings = transport.Settings

      try
        try
          try
            let stop = transport.Client.StopConsuming endpoint.SubscriptionName
            do! waitWith timeout cancellationToken stop
          with
          | :? TimeoutException ->
            settings.Client.log $"timed out stopping subscription '{endpoint.SubscriptionName}'"
          | :? OperationCanceledException -> ()
          | ex ->
            settings.Client.log $"error stopping subscription '{endpoint.SubscriptionName}': {ex.Message}"
        finally
          lock lifecycle (fun () -> accepting <- false)

        let mutable continueDrain = true

        while continueDrain do
          let wait =
            lock lifecycle (fun () ->
              if inFlight = 0 then
                continueDrain <- false
                None
              else
                match drained with
                | Some tcs -> Some tcs.Task
                | None ->
                  let tcs = TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously)
                  drained <- Some tcs
                  Some tcs.Task)

          match wait with
          | Some w ->
            try
              do! waitWith timeout cancellationToken w
            with
            | :? TimeoutException ->
              settings.Client.log $"timed out draining {inFlight} in-flight deliveries for '{endpoint.SubscriptionName}'"
              continueDrain <- false
            | :? OperationCanceledException -> continueDrain <- false
          | None -> ()
      finally
        lock lifecycle (fun () ->
          accepting <- false
          settlementsBlocked <- true)
    }

  member this.StartAsync() =
    task {
      let client = transport.Client
      let topics = List.ofSeq endpoint.Topics
      let (credit, mode, retry) = endpoint.ResolvedSettings
      let concurrency = max 1 transport.Settings.DeclarationConcurrency

      if topics.Length <= 1 || concurrency = 1 then
        for t in topics do
          do! client.DeclareTopicAsync(t, transport.Settings.Partitions)
      else
        use gate = new SemaphoreSlim(min concurrency topics.Length, min concurrency topics.Length)

        let declarations =
          topics
          |> Seq.map (fun t ->
            task {
              do! gate.WaitAsync()

              try
                do! client.DeclareTopicAsync(t, transport.Settings.Partitions)
              finally
                gate.Release() |> ignore
            }
            :> Task)

        do! Task.WhenAll declarations

      do! client.DeclareSubscriptionAsync(endpoint.SubscriptionName, topics, mode, retry)

      do!
        client.ConsumeWithConnection(
          endpoint.SubscriptionName,
          credit,
          fun connection d -> this.DispatchTracked(connection, d)
        )
    }

  member private this.ProcessDelivery(connection: Connection, delivery: Delivery) : Task =
    task {
      let client = transport.Client
      let settings = transport.Settings
      let mutable tag = delivery.tag

      try
        try
          let! transformed = settings.TransformDelivery.Invoke delivery
          tag <- transformed.tag
          let e = toEnvelope connection transformed
          do! receiver.ReceivedAsync(this, e :> Envelope)
        with
        | :? DeliveryAckException ->
          do! settleBestEffort (fun () -> client.AckOnAsync(connection, tag))
        | :? DeliveryRetryException as e ->
          do! settleBestEffort (fun () -> client.NackOnAsync(connection, tag, false, e.Message))
        | :? DeliveryDeadLetterException as e ->
          do! settleBestEffort (fun () -> client.NackOnAsync(connection, tag, true, e.Message))
        | ex ->
          settings.Client.log $"receive failed: {ex.Message}"

          do!
            settleBestEffort (fun () ->
              client.NackOnAsync(connection, tag, false, $"{ex.GetType().Name}: {ex.Message}"))
      with ex ->
        settings.Client.log $"receive failed: {ex.Message}"
    }

  member private this.DispatchTracked(connection: Connection, delivery: Delivery) =
    let mutable started: Task option = None

    lock lifecycle (fun () ->
      if accepting then
        inFlight <- inFlight + 1
        started <- Some(Task.Run(Func<Task>(fun () -> this.ProcessDelivery(connection, delivery)))))

    match started with
    | Some work ->
      task {
        try
          do! work
        with _ ->
          ()

        let mutable signal: TaskCompletionSource option = None

        lock lifecycle (fun () ->
          inFlight <- inFlight - 1

          if inFlight = 0 then
            match drained with
            | Some tcs ->
              drained <- None
              signal <- Some tcs
            | None -> ())

        match signal with
        | Some tcs -> tcs.TrySetResult() |> ignore
        | None -> ()
      }
      |> ignore
    | None -> ()

  member private this.StopOnce(timeout: TimeSpan, cancellationToken: CancellationToken) =
    lock lifecycle (fun () ->
      match stopTask with
      | Some t -> t
      | None ->
        let t = stopCore timeout cancellationToken
        stopTask <- Some t
        t)

  member this.StopAsync() : Task =
    this.StopOnce(transport.Settings.ShutdownTimeout, CancellationToken.None)

  member this.StopAsync(cancellationToken: CancellationToken) : Task =
    this.StopOnce(transport.Settings.ShutdownTimeout, cancellationToken)

  member this.StopAsync(timeout: TimeSpan) : Task =
    this.StopOnce(timeout, CancellationToken.None)

  member this.DisposeAsync() : ValueTask = ValueTask(this.StopAsync())

  interface IAsyncDisposable with
    member this.DisposeAsync() = ValueTask(this.StopAsync())

  interface IListener with
    member _.Address = endpoint.Uri
    member _.Pipeline = receiver.Pipeline

    member _.CompleteAsync(envelope) =
      match envelope with
      | :? ArteriaEnvelope as e ->
        ValueTask(
          settleBestEffort (fun () -> transport.Client.AckOnAsync(e.Connection, e.Tag))
        )
      | _ -> ValueTask.CompletedTask

    member _.DeferAsync(envelope) =
      match envelope with
      | :? ArteriaEnvelope as e ->
        ValueTask(
          settleBestEffort (fun () -> transport.Client.NackOnAsync(e.Connection, e.Tag, false, "deferred"))
        )
      | _ -> ValueTask.CompletedTask

    member _.StopAsync() = ValueTask(this.StopAsync())

  interface ISupportDeadLetterQueue with
    member _.NativeDeadLetterQueueEnabled = true

    member _.MoveToErrorsAsync(envelope, ex) =
      let settle () =
        match envelope with
        | :? ArteriaEnvelope as e ->
          match ex with
          | :? DeliveryAckException -> transport.Client.AckOnAsync(e.Connection, e.Tag)
          | _ ->
            let dead =
              match ex with
              | :? DeliveryDeadLetterException -> true
              | :? DeliveryRetryException -> false
              | DeadLetter _ -> true
              | _ -> not transport.Settings.RetryInBroker

            transport.Client.NackOnAsync(e.Connection, e.Tag, dead, $"{ex.GetType().Name}: {ex.Message}")
        | _ -> Task.CompletedTask

      settleBestEffort settle

/// A subscription for `messageType` marked as coming from a routing convention, like the ones
/// Wolverine's own conventions add (`Subscription.ForConventionalType` is internal in 6.63).
/// Unmarked, explicit routing would also treat it as a publish rule.
module private Subscriptions =
  let conventional (messageType: Type) =
    let s = Subscription.ForType messageType

    match typeof<Subscription>.GetProperty("IsFromConvention", Reflection.BindingFlags.NonPublic ||| Reflection.BindingFlags.Instance) with
    | null -> ()
    | p -> p.SetValue(s, true)

    s

/// Sends each message type no local handler takes to its topic(s), and binds every handled type
/// (or mapped topic) to its subscription: a topic mapped to a named subscription, else a named
/// subscription that lists the type, else the default subscription.
type ArteriaRoutingConvention(transport: ArteriaTransport) =
  let handled = HashSet<Type>()

  let typeSubscriptions =
    let map = Dictionary<Type, string>()

    for KeyValue(name, settings) in transport.Settings.NamedSubscriptions do
      for t in settings.MessageTypes do
        match map.TryGetValue t with
        | true, other when other <> name ->
          invalidOp $"message type {t.FullName} is assigned to subscriptions '{other}' and '{name}'; a message type may belong to only one subscription"
        | _ -> map[t] <- name

    map

  let topicSubscriptions =
    let map = Dictionary<string, string>(StringComparer.Ordinal)

    for KeyValue(name, settings) in transport.Settings.NamedSubscriptions do
      for topic in settings.Topics do
        match map.TryGetValue topic with
        | true, other when other <> name ->
          invalidOp $"topic '{topic}' is assigned to subscriptions '{other}' and '{name}'; a topic may belong to only one subscription"
        | _ -> map[topic] <- name

    map

  let defaultSubscription (runtime: IWolverineRuntime) =
    let name =
      if String.IsNullOrEmpty transport.Settings.SubscriptionName then
        Naming.topicFor runtime.Options.ServiceName
      else
        transport.Settings.SubscriptionName

    transport.Settings.SubscriptionName <- name
    name

  interface IMessageRoutingConvention with
    member _.DiscoverListeners(runtime, handledMessageTypes) =
      for t in handledMessageTypes do
        handled.Add t |> ignore

      let external =
        handledMessageTypes
        |> Seq.filter (fun t -> not (t.Namespace |> isNull) && not (t.Namespace.StartsWith "Wolverine"))
        |> List.ofSeq

      let defaultName = defaultSubscription runtime

      for KeyValue(t, name) in typeSubscriptions do
        if not (handled.Contains t) then
          invalidOp $"subscription '{name}' names message type {t.FullName}, but this host has no handler for it"

      for KeyValue(name, settings) in transport.Settings.NamedSubscriptions do
        if name <> defaultName && settings.MessageTypes.Count = 0 && settings.Topics.Count = 0 then
          invalidOp $"subscription '{name}' has no MessageTypes or Topics; add at least one or remove it"

      for t in external do
        let mapped =
          match transport.Settings.GetTypeTopics t with
          | [] -> [ Naming.topicForType t ]
          | topics -> topics

        for topic in mapped do
          let name =
            match topicSubscriptions.TryGetValue topic with
            | true, n -> n
            | _ ->
              match typeSubscriptions.TryGetValue t with
              | true, n -> n
              | _ -> defaultName

          let sub = transport.Subscription name
          sub.Topics.Add topic |> ignore
          sub.IsListener <- true

    member _.DiscoverSenders(messageType, runtime) =
      if handled.Contains messageType then
        Seq.empty
      else
        let mapped =
          match transport.Settings.GetTypeTopics messageType with
          | [] -> [ Naming.topicForType messageType ]
          | topics -> topics

        mapped
        |> Seq.map (fun name ->
          let topic = transport.Topic name

          // A subscription marks the endpoint as a sender, so `AllSenders` policies (the Works
          // outbox's inline send and failure handling) apply when Wolverine compiles it.
          lock topic (fun () ->
            if not (topic.Subscriptions |> Seq.exists (fun s -> s.Matches messageType)) then
              topic.Subscriptions.Add(Subscriptions.conventional messageType))

          runtime.Endpoints.GetOrBuildSendingAgent(topic.Uri).Endpoint)
        |> Seq.toList
        |> List.toSeq

[<Extension>]
type ArteriaExtensions =
  /// Uses Arteria for every message type this app does not handle itself.
  [<Extension>]
  static member UseArteria(options: WolverineOptions, configure: Action<ArteriaSettings>) =
    let transport = options.Transports.GetOrCreate<ArteriaTransport>()
    configure.Invoke transport.Settings
    options.RouteWith(ArteriaRoutingConvention(transport))
    transport
