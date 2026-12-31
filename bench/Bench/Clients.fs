/// One publisher or consumer per connection, for either broker.
module Bench.Clients

open System
open System.Buffers.Binary
open System.Collections.Generic
open System.Text
open System.Threading
open System.Threading.Tasks
open Arteria
open Arteria.Wire
open Confluent.Kafka
open Confluent.Kafka.Admin
open RabbitMQ.Client
open RabbitMQ.Client.Events
open Bench.Brokers
open Bench.Util

type IPublisher =
  inherit IAsyncDisposable
  /// Completes when the broker confirmed the message as stored durably.
  abstract Publish: byte[] -> Task
  /// A message to any topic, with an id and headers.
  abstract PublishEvent: topic: string * id: Guid * headers: (string * string) list * body: byte[] -> Task

type IConsumer =
  inherit IAsyncDisposable
  /// Starts deliveries; `onMessage` gets the send timestamp from the first 8 bytes of every
  /// message, which is then acked.
  abstract Start: (int64 -> unit) -> Task

/// Names of one scenario's topic/exchange and subscription/queue. Kafka needs the list of
/// topics a subscription consumes, since a consumer group subscribes to topics directly.
type Names = { topic: string; subscription: string; topics: string list }

let Credit = 256

// ---- Arteria ----

/// The client batches queued publishes by count (default 256), not by bytes, and the broker
/// refuses a PUBLISH frame over max_frame (1114112 B by default). 256 messages of 16 KiB would
/// be 4 MiB, so publishers of large messages get a smaller batch.
/// ARTERIA_BENCH_MAX_BATCH overrides it, to reproduce the failure.
let arteriaMaxBatch (size: int) =
  match Environment.GetEnvironmentVariable "ARTERIA_BENCH_MAX_BATCH" with
  | null
  | "" -> max 1 (min 256 (1_000_000 / (size + 128)))
  | v -> int v

let private arteriaClient (name: string) (maxBatch: int) (port: int) =
  task {
    let c =
      new ArteriaClient(
        { ClientOptions.Default with
            maxBatch = maxBatch
            connection =
              { ConnectionOptions.Default with
                  host = "127.0.0.1"
                  port = port
                  name = name
                  token = Token } }
      )

    do! c.StartAsync()
    return c
  }

let private arteriaDeclare (names: Names) =
  task {
    let! c = arteriaClient "bench-admin" 256 ArteriaPort
    do! c.DeclareTopicAsync(names.topic, ArteriaPartitions)
    do! c.DeclareSubscriptionAsync(names.subscription, [ names.topic ])
    do! c.DisposeAsync()
  }

/// Publisher `i` connects to `port`; on a cluster, publisher i to node i, round the nodes.
let private arteriaPublisher (names: Names) (size: int) (i: int) (port: int) =
  task {
    let! c = arteriaClient $"bench-pub-{i}" (arteriaMaxBatch size) port

    return
      { new IPublisher with
          member _.Publish body = c.PublishAsync(names.topic, body) :> Task

          member _.PublishEvent(topic, id, headers, body) =
            c.PublishAsync
              { topic = topic
                key = ""
                id = Id.OfGuid id
                headers = headers |> List.map (fun (k, v) -> { key = k; value = v })
                body = body }
            :> Task

          member _.DisposeAsync() = c.DisposeAsync() }
  }

let private arteriaConsumer (names: Names) (i: int) (port: int) =
  task {
    let! c = arteriaClient $"bench-con-{i}" 256 port

    return
      { new IConsumer with
          member _.Start onMessage =
            // SubscribeAsync acks each delivery after the handler returns.
            c.SubscribeAsync(
              names.subscription,
              uint32 Credit,
              fun d ->
                onMessage (BinaryPrimitives.ReadInt64LittleEndian(ReadOnlySpan d.body))
                Task.CompletedTask
            )
          member _.DisposeAsync() = c.DisposeAsync() }
  }

// ---- RabbitMQ ----

let private factory () =
  ConnectionFactory(HostName = "127.0.0.1", Port = RabbitPort, UserName = "bench", Password = Token)

let private queueArgs: IDictionary<string, obj> =
  let d = Dictionary<string, obj>()
  d["x-queue-type"] <- box "classic"
  d

let private rabbitDeclare (names: Names) =
  task {
    use! conn = factory().CreateConnectionAsync("bench-admin")
    use! ch = conn.CreateChannelAsync()
    do! ch.ExchangeDeclareAsync(names.topic, ExchangeType.Fanout, durable = true, autoDelete = false)

    let! _ =
      ch.QueueDeclareAsync(names.subscription, durable = true, exclusive = false, autoDelete = false, arguments = queueArgs)

    do! ch.QueueBindAsync(names.subscription, names.topic, "")
    do! ch.CloseAsync()
    do! conn.CloseAsync()
  }

let private rabbitPublisher (names: Names) (i: int) =
  task {
    let! conn = factory().CreateConnectionAsync($"bench-pub-{i}")
    // Confirm tracking makes BasicPublishAsync complete on the broker's ack. The library's
    // default rate limiter (128 outstanding, throttling from 50%) is off: the bench's own
    // window bounds the unconfirmed messages, the same way for both brokers.
    let options = CreateChannelOptions(true, true, null, Nullable())
    let! ch = conn.CreateChannelAsync(options)
    let props = BasicProperties(Persistent = true)

    return
      { new IPublisher with
          member _.Publish body =
            ch.BasicPublishAsync(names.topic, "", false, props, ReadOnlyMemory body).AsTask()

          member _.PublishEvent(topic, id, headers, body) =
            let h = Dictionary<string, obj>()

            for k, v in headers do
              h[k] <- box v

            let p = BasicProperties(Persistent = true, MessageId = string id, Headers = h)
            ch.BasicPublishAsync(topic, "", false, p, ReadOnlyMemory body).AsTask()

          member _.DisposeAsync() =
            ValueTask(
              task {
                do! ch.CloseAsync()
                do! conn.CloseAsync()
                conn.Dispose()
              }
            ) }
  }

let private rabbitConsumer (names: Names) (i: int) =
  task {
    let! conn = factory().CreateConnectionAsync($"bench-con-{i}")
    let! ch = conn.CreateChannelAsync()
    do! ch.BasicQosAsync(0u, uint16 Credit, false)

    return
      { new IConsumer with
          member _.Start onMessage =
            task {
              let consumer = AsyncEventingBasicConsumer(ch)

              consumer.add_ReceivedAsync (
                AsyncEventHandler<BasicDeliverEventArgs>(fun _ ea ->
                  onMessage (BinaryPrimitives.ReadInt64LittleEndian ea.Body.Span)
                  ch.BasicAckAsync(ea.DeliveryTag, false).AsTask())
              )

              let! _ = ch.BasicConsumeAsync(names.subscription, false, consumer)
              ()
            }
          member _.DisposeAsync() =
            ValueTask(
              task {
                do! ch.CloseAsync()
                do! conn.CloseAsync()
                conn.Dispose()
              }
            ) }
  }

// ---- Kafka ----

let private kafkaBootstrap (kind: Kind) =
  if kind = KafkaCluster then
    [ for i in 0 .. KafkaClusterNodes - 1 -> $"127.0.0.1:{kafkaClusterClientPort i}" ]
    |> String.concat ","
  else
    $"127.0.0.1:{KafkaPort}"

/// Producer-side configuration: durable topic (persistent messages in Kafka), confirm after
/// the leader has appended the record to all in-sync replicas (`acks=all`, one replica per
/// partition here). Linger (5 ms) and no idempotence are librdkafka's defaults; the
/// benchmark's window of 256 unconfirmed publishes and batching are the same shape as the
/// other clients.
let private kafkaProducerConfig (kind: Kind) (name: string) =
  let cfg = ProducerConfig()
  cfg.BootstrapServers <- kafkaBootstrap kind
  cfg.ClientId <- name
  cfg.Acks <- Nullable Acks.All
  cfg.EnableIdempotence <- Nullable false
  cfg.LingerMs <- Nullable 5.0
  cfg.MessageTimeoutMs <- Nullable 30000
  cfg.AllowAutoCreateTopics <- Nullable false
  cfg

/// Consumer-side configuration: one consumer group per subscription, read topics from the
/// earliest available record so an offline subscription catches up, and store/commit offsets
/// only for messages actually handed to the application (ack after handling, like the other
/// brokers). Offsets are committed on revocation and on dispose. A short heartbeat interval
/// keeps short-lived bench consumer groups rebalancing in about 100 ms instead of 3 s.
let private kafkaConsumerConfig (kind: Kind) (name: string) (group: string) =
  let cfg = ConsumerConfig()
  cfg.BootstrapServers <- kafkaBootstrap kind
  cfg.ClientId <- name
  cfg.GroupId <- group
  cfg.HeartbeatIntervalMs <- Nullable 100
  cfg.FetchWaitMaxMs <- Nullable 50
  cfg.EnableAutoCommit <- Nullable false
  cfg.EnableAutoOffsetStore <- Nullable false
  cfg.AutoOffsetReset <- Nullable AutoOffsetReset.Earliest
  cfg.AllowAutoCreateTopics <- Nullable false
  cfg

let private kafkaCreateTopics (kind: Kind) (topics: string list) =
  task {
    use admin = AdminClientBuilder(AdminClientConfig(BootstrapServers = kafkaBootstrap kind)).Build()

    let specs =
      topics
      |> List.map (fun t ->
        TopicSpecification(Name = t, NumPartitions = KafkaPartitions, ReplicationFactor = 1s))

    try
      do! admin.CreateTopicsAsync(specs)
    with :? CreateTopicsException as e ->
      let unexpected =
        e.Results
        |> Seq.tryFind (fun r -> r.Error.IsError && r.Error.Code <> ErrorCode.TopicAlreadyExists)

      match unexpected with
      | Some r -> raise (InvalidOperationException($"create Kafka topic {r.Topic}: {r.Error.Reason}", e))
      | None -> ()
  }

let private kafkaPublisher (kind: Kind) (names: Names) (i: int) =
  task {
    let producer = ProducerBuilder<byte[], byte[]>(kafkaProducerConfig kind $"bench-pub-{i}").Build()

    let produce (topic: string) (headers: (string * string) list) (body: byte[]) =
      task {
        let msg = Message<byte[], byte[]>()

        if not headers.IsEmpty then
          let h = Headers()

          for k, v in headers do
            h.Add(k, Encoding.UTF8.GetBytes v)

          msg.Headers <- h

        msg.Key <- null
        msg.Value <- body
        let reply = TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously)

        producer.Produce(
          topic,
          msg,
          Action<DeliveryReport<byte[], byte[]>>(fun report ->
            if report.Error.IsError || report.Status <> PersistenceStatus.Persisted then
              reply.TrySetException(
                InvalidOperationException($"Kafka delivery failed: {report.Error.Reason} ({report.Status})")
              )
              |> ignore
            else
              reply.TrySetResult() |> ignore)
        )

        return! reply.Task
      }

    return
      { new IPublisher with
          member _.Publish body = produce names.topic [] body :> Task
          member _.PublishEvent(topic, _, headers, body) = produce topic headers body :> Task
          member _.DisposeAsync() =
            ValueTask(
              task {
                producer.Flush(TimeSpan.FromSeconds(10.0)) |> ignore
                producer.Dispose()
              }
            ) }
  }

let private kafkaTrace = Environment.GetEnvironmentVariable "ARTERIA_BENCH_KAFKA_TRACE" = "1"

let private kafkaLog (text: string) =
  if kafkaTrace then log $"kafka-consumer: {text}"

let private kafkaConsumer (kind: Kind) (names: Names) (i: int) =
  task {
    let topics = if names.topics.IsEmpty then [ names.topic ] else names.topics
    let cts = new CancellationTokenSource()

    let builder =
      ConsumerBuilder<byte[], byte[]>(kafkaConsumerConfig kind $"bench-con-{i}" names.subscription)

    builder.SetPartitionsAssignedHandler(
      Action<IConsumer<byte[], byte[]>, List<TopicPartition>>(fun _ parts ->
        kafkaLog $"{names.subscription}/{i} assigned {parts.Count}")
    )
    |> ignore

    builder.SetPartitionsRevokedHandler(
      Action<IConsumer<byte[], byte[]>, List<TopicPartitionOffset>>(fun c _ ->
        try
          c.Commit() |> ignore
        with _ ->
          ())
    )
    |> ignore

    let consumer = builder.Build()
    let loopDone = TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously)
    let mutable started = false

    return
      { new IConsumer with
          member _.Start onMessage =
            let joined = String.Join(",", topics)
            kafkaLog $"{names.subscription}/{i} start on {joined}"
            consumer.Subscribe(topics)
            let mutable first = true

            let loop =
              Thread(fun () ->
                try
                  try
                    while not cts.IsCancellationRequested do
                      let result = consumer.Consume(cts.Token)

                      if not (isNull result) then
                        if first then
                          first <- false
                          kafkaLog $"{names.subscription}/{i} first message"
                        consumer.StoreOffset(result)
                        onMessage (BinaryPrimitives.ReadInt64LittleEndian(ReadOnlySpan result.Message.Value))
                  with
                  | :? OperationCanceledException -> ()
                  | :? ConsumeException as e ->
                    if not cts.IsCancellationRequested then
                      log $"kafka consumer {names.subscription}/{i}: {e.Error.Reason}"
                  | e ->
                    if not cts.IsCancellationRequested then
                      log $"kafka consumer {names.subscription}/{i}: {e.Message}"
                finally
                  loopDone.TrySetResult() |> ignore)

            loop.IsBackground <- true
            started <- true
            loop.Start()
            Task.CompletedTask

          member _.DisposeAsync() =
            ValueTask(
              task {
                cts.Cancel()

                if started then
                  try
                    do! loopDone.Task.WaitAsync(TimeSpan.FromSeconds(10.0))
                  with :? TimeoutException ->
                    ()

                try
                  consumer.Commit() |> ignore
                with _ ->
                  ()

                try
                  consumer.Close()
                with e ->
                  log $"kafka consumer close: {e.Message}"

                consumer.Dispose()
                cts.Dispose()
                kafkaLog $"{names.subscription}/{i} disposed"
              }
            ) }
  }

// ---- topology of several topics and subscriptions ----

/// Declares every topic and each subscription bound to its topics: on Arteria topics and
/// subscriptions, on RabbitMQ a fanout exchange per topic and a queue per subscription, on
/// Kafka one durable topic with six partitions per topic (a subscription is a consumer
/// group that subscribes to its bound topics).
let declareTopology (kind: Kind) (topics: string list) (subscriptions: (string * string list) list) : Task =
  match kind with
  | k when k.IsArteriaBroker ->
    task {
      let! c = arteriaClient "bench-admin" 256 ArteriaPort

      for t in topics do
        do! c.DeclareTopicAsync(t, ArteriaPartitions)

      for sub, bound in subscriptions do
        do! c.DeclareSubscriptionAsync(sub, bound)

      do! c.DisposeAsync()
    }
  | k when k.IsKafkaBroker -> kafkaCreateTopics k topics
  | _ ->
    task {
      use! conn = factory().CreateConnectionAsync("bench-admin")
      use! ch = conn.CreateChannelAsync()

      for t in topics do
        do! ch.ExchangeDeclareAsync(t, ExchangeType.Fanout, durable = true, autoDelete = false)

      for sub, bound in subscriptions do
        let! _ = ch.QueueDeclareAsync(sub, durable = true, exclusive = false, autoDelete = false, arguments = queueArgs)

        for t in bound do
          do! ch.QueueBindAsync(sub, t, "")

      do! ch.CloseAsync()
      do! conn.CloseAsync()
    }

// ---- dispatch ----

let declare (kind: Kind) (names: Names) : Task =
  match kind with
  | k when k.IsArteriaBroker -> arteriaDeclare names
  | k when k.IsKafkaBroker -> kafkaCreateTopics k [ names.topic ]
  | _ -> rabbitDeclare names

let publisher (kind: Kind) (names: Names) (size: int) (i: int) : Task<IPublisher> =
  match kind with
  | k when k.IsArteriaBroker -> arteriaPublisher names size i (clientPort kind i)
  | k when k.IsKafkaBroker -> kafkaPublisher k names i
  | _ -> rabbitPublisher names i

let consumer (kind: Kind) (names: Names) (i: int) : Task<IConsumer> =
  match kind with
  // Consumer i sits one node after publisher i, so deliveries cross a link too.
  | k when k.IsArteriaBroker -> arteriaConsumer names i (clientPort kind (i + 1))
  | k when k.IsKafkaBroker -> kafkaConsumer k names i
  | _ -> rabbitConsumer names i
