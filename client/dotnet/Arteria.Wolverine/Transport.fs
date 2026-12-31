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

  member internal _.Resolve(defaultCredit: uint32, defaultMode: Mode, defaultRetry: Retry) =
    ((if hasCredit then credit else defaultCredit),
     (if hasMode then mode else defaultMode),
     (if hasRetry then retry else defaultRetry))

/// How the transport connects and consumes.
type ArteriaSettings() =
  let subscriptions = ConcurrentDictionary<string, ArteriaSubscriptionSettings>()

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
  let mutable client: ArteriaClient option = None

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
    member _.DisposeAsync() =
      match client with
      | Some c -> c.DisposeAsync()
      | None -> ValueTask.CompletedTask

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
and ArteriaListener(endpoint: ArteriaSubscription, transport: ArteriaTransport, receiver: IReceiver) =
  let mapper = ArteriaMapper(endpoint)

  let toEnvelope (connection: Connection) (d: Delivery) =
    let e = ArteriaEnvelope(d.tag, connection)
    mapper.MapIncomingToEnvelope(e, d)
    e.Data <- d.body
    e.Destination <- endpoint.Uri

    if String.IsNullOrEmpty e.MessageType then
      match d.headers |> List.tryFind (fun h -> h.key = "type") with
      | Some h -> e.MessageType <- h.value
      | None -> ()

    e

  member this.StartAsync() =
    task {
      let client = transport.Client
      let topics = List.ofSeq endpoint.Topics
      let (credit, mode, retry) = endpoint.ResolvedSettings

      for t in topics do
        do! client.DeclareTopicAsync(t, transport.Settings.Partitions)

      do! client.DeclareSubscriptionAsync(endpoint.SubscriptionName, topics, mode, retry)

      do!
        client.ConsumeWithConnection(
          endpoint.SubscriptionName,
          credit,
          fun connection d ->
            Task.Run(fun () ->
              task {
                let mutable tag = d.tag

                try
                  let! transformed = transport.Settings.TransformDelivery.Invoke d
                  tag <- transformed.tag
                  let e = toEnvelope connection transformed
                  do! receiver.ReceivedAsync(this, e :> Envelope)
                with ex ->
                  transport.Settings.Client.log $"receive failed: {ex.Message}"

                  try
                    do! transport.Client.NackOnAsync(connection, tag, false, $"{ex.GetType().Name}: {ex.Message}")
                  with _ ->
                    ()
              }
              :> Task)
            |> ignore
        )
    }

  interface IListener with
    member _.Address = endpoint.Uri
    member _.Pipeline = receiver.Pipeline

    member _.CompleteAsync(envelope) =
      match envelope with
      | :? ArteriaEnvelope as e -> ValueTask(transport.Client.AckOnAsync(e.Connection, e.Tag))
      | _ -> ValueTask.CompletedTask

    member _.DeferAsync(envelope) =
      match envelope with
      | :? ArteriaEnvelope as e -> ValueTask(transport.Client.NackOnAsync(e.Connection, e.Tag, false, "deferred"))
      | _ -> ValueTask.CompletedTask

    member _.StopAsync() =
      ValueTask(transport.Client.StopConsuming endpoint.SubscriptionName)

    member this.DisposeAsync() = (this :> IListener).StopAsync()

  interface ISupportDeadLetterQueue with
    member _.NativeDeadLetterQueueEnabled = true

    member _.MoveToErrorsAsync(envelope, ex) =
      let dead =
        match ex with
        | DeadLetter _ -> true
        | _ -> not transport.Settings.RetryInBroker

      match envelope with
      | :? ArteriaEnvelope as e -> transport.Client.NackOnAsync(e.Connection, e.Tag, dead, $"{ex.GetType().Name}: {ex.Message}")
      | _ -> Task.CompletedTask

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

/// Sends each message type no local handler takes to its topic, and binds every handled type to
/// its subscription: a named subscription that lists it, else the default subscription.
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
        if name <> defaultName && settings.MessageTypes.Count = 0 then
          invalidOp $"subscription '{name}' has no MessageTypes; add at least one or remove it"

      for t in external do
        let name =
          match typeSubscriptions.TryGetValue t with
          | true, n -> n
          | _ -> defaultName

        let sub = transport.Subscription name
        sub.Topics.Add(Naming.topicForType t) |> ignore
        sub.IsListener <- true

    member _.DiscoverSenders(messageType, runtime) =
      if handled.Contains messageType then
        Seq.empty
      else
        let topic = transport.Topic(Naming.topicForType messageType)

        // A subscription marks the endpoint as a sender, so `AllSenders` policies (the Works
        // outbox's inline send and failure handling) apply when Wolverine compiles it.
        lock topic (fun () ->
          if not (topic.Subscriptions |> Seq.exists (fun s -> s.Matches messageType)) then
            topic.Subscriptions.Add(Subscriptions.conventional messageType))

        Seq.singleton (runtime.Endpoints.GetOrBuildSendingAgent(topic.Uri).Endpoint)

[<Extension>]
type ArteriaExtensions =
  /// Uses Arteria for every message type this app does not handle itself.
  [<Extension>]
  static member UseArteria(options: WolverineOptions, configure: Action<ArteriaSettings>) =
    let transport = options.Transports.GetOrCreate<ArteriaTransport>()
    configure.Invoke transport.Settings
    options.RouteWith(ArteriaRoutingConvention(transport))
    transport
