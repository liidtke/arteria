/// A mixed workload: several topics, two subscriptions, bodies of different sizes, two
/// publishing connections. The layout and the messages are the same for every broker.
///
///   topic      owner   subscribers  body (JSON)         share of the steady mix
///   evt-tiny   pub-a   sub-a        a few bytes         40%
///   evt-large  pub-a   sub-b        0.5 to 1.5 KB       40%
///   evt-small  pub-a   sub-b        about 150 B         4%
///   evt-orphan pub-a   none         about 280 B         10%
///   evt-micro  pub-b   sub-a        about 80 B          3%
///   evt-batch  pub-a   sub-b        1 to 4 KB           3%
///
/// The mix, the sizes and the rate are assumptions that stand for a small event-driven system:
/// frequent tiny notifications, a few large records, a topic nobody consumes. Change them here.
module Bench.Mixed

open System
open System.Collections.Generic
open System.Diagnostics
open System.IO
open System.Text.Json
open System.Threading
open System.Threading.Tasks
open Bench.Util
open Bench.Sampler
open Bench.Brokers
open Bench.Clients
open Bench.Scenarios

let SubA = "sub-a"
let SubB = "sub-b"
let PubA = "pub-a"
let PubB = "pub-b"

type EventType =
  { topic: string
    /// The publishing connection.
    owner: string
    /// Subscriptions bound to the topic. None: the topic exists and nobody is bound.
    subscribers: string list
    /// Share of the steady-state traffic, in percent.
    weight: int
    body: Random -> int -> byte[] }

// ---- bodies ----

let private words =
  [| "alpha"; "bravo"; "charlie"; "delta"; "echo"; "foxtrot"; "golf"; "hotel"; "india"; "juliet"
     "kilo"; "lima"; "mike"; "november"; "oscar"; "papa"; "quebec"; "romeo"; "sierra"; "tango" |]

let private text (rng: Random) (minWords: int) (maxWords: int) =
  String.Join(" ", [| for _ in 1 .. rng.Next(minWords, maxWords + 1) -> words[rng.Next words.Length] |])

let private json (write: Utf8JsonWriter -> unit) =
  use ms = new MemoryStream()

  do
    use w = new Utf8JsonWriter(ms)
    w.WriteStartObject()
    write w
    w.WriteEndObject()

  ms.ToArray()

let private ints (w: Utf8JsonWriter) (name: string) (rng: Random) (minCount: int) (maxCount: int) =
  w.WriteStartArray name

  for _ in 1 .. rng.Next(minCount, maxCount + 1) do
    w.WriteNumberValue(rng.Next(1, 500))

  w.WriteEndArray()

let private guid (rng: Random) =
  let b = Array.zeroCreate<byte> 16
  rng.NextBytes b
  Guid b

let private tiny (_: Random) (n: int) = json (fun w -> w.WriteNumber("id", n))

let private large (rng: Random) (n: int) =
  json (fun w ->
    w.WriteNumber("id", n)
    w.WriteString("name", text rng 2 3)
    w.WriteString("email", $"user{n}@example.com")
    w.WriteString("role", [| "admin"; "manager"; "user" |][rng.Next 3])
    w.WriteBoolean("active", true)
    w.WriteString("group", text rng 2 3)
    w.WriteStartArray "grants"

    for _ in 1 .. rng.Next(2, 9) do
      w.WriteStartObject()
      w.WriteNumber("id", rng.Next(1, 100000))
      w.WriteNumber("owner", n)
      w.WriteString("resource", words[rng.Next words.Length])
      w.WriteString("kind", [| "module"; "team"; "project" |][rng.Next 3])
      w.WriteStartArray "permissions"

      for _ in 1 .. rng.Next(1, 5) do
        w.WriteStringValue([| "view"; "create"; "edit"; "delete"; "approve" |][rng.Next 5])

      w.WriteEndArray()
      w.WriteNumber("group", rng.Next(1, 40))
      w.WriteEndObject()

    w.WriteEndArray()
    ints w "teams" rng 1 6
    ints w "projects" rng 0 5
    ints w "labels" rng 0 8
    w.WriteString("updated", DateTime.UtcNow))

let private small (rng: Random) (_: int) =
  json (fun w ->
    w.WriteNumber("id", rng.Next(1, 500))
    w.WriteString("name", text rng 2 4)
    w.WriteString("area", [| "ops"; "finance"; "legal" |][rng.Next 3])
    w.WriteNumber("group", rng.Next(1, 40))
    w.WriteString("owner", text rng 1 3)
    w.WriteBoolean("active", true))

let private orphan (rng: Random) (_: int) =
  json (fun w ->
    w.WriteNumber("id", rng.Next(1, 1000000))
    w.WriteString("ref", guid rng)
    w.WriteNumber("group", rng.Next(1, 40))
    w.WriteString("groupName", text rng 2 3)
    w.WriteNumber("a", rng.Next(1, 200))
    w.WriteNumber("b", rng.Next(1, 400))
    w.WriteNumber("amount", decimal (rng.Next(1000, 5000000)) / 100m)
    w.WriteString("date", DateTime.UtcNow.Date)
    w.WriteNumber("by", rng.Next(1, 5000)))

let private micro (rng: Random) (_: int) =
  json (fun w ->
    w.WriteNumber("group", rng.Next(1, 40))
    w.WriteNumber("a", rng.Next(1, 200))
    w.WriteString("month", DateTime(2026, rng.Next(1, 13), 1)))

let private batch (rng: Random) (_: int) =
  json (fun w ->
    w.WriteNumber("group", rng.Next(1, 40))
    w.WriteNumber("a", rng.Next(1, 200))
    w.WriteString("month", DateTime(2026, rng.Next(1, 13), 1))
    w.WriteStartArray "items"

    for _ in 1 .. rng.Next(3, 21) do
      w.WriteStartObject()
      w.WriteString("id", string (guid rng))
      w.WriteString("description", text rng 6 14)
      w.WriteString("source", [| "document"; "payment" |][rng.Next 2])
      w.WriteString("policy", [| "pending"; "unpaid" |][rng.Next 2])
      w.WriteString("status", [| "warning"; "error" |][rng.Next 2])
      w.WriteEndObject()

    w.WriteEndArray())

let Tiny = { topic = "evt-tiny"; owner = PubA; subscribers = [ SubA ]; weight = 40; body = tiny }
let Large = { topic = "evt-large"; owner = PubA; subscribers = [ SubB ]; weight = 40; body = large }
let Small = { topic = "evt-small"; owner = PubA; subscribers = [ SubB ]; weight = 4; body = small }
let Orphan = { topic = "evt-orphan"; owner = PubA; subscribers = []; weight = 10; body = orphan }
let Micro = { topic = "evt-micro"; owner = PubB; subscribers = [ SubA ]; weight = 3; body = micro }
let Batch = { topic = "evt-batch"; owner = PubA; subscribers = [ SubB ]; weight = 3; body = batch }

let Types = [ Tiny; Large; Small; Orphan; Micro; Batch ]

// ---- plans ----

type Planned =
  { ty: EventType
    id: Guid
    headers: (string * string) list
    body: byte[]
    /// Milliseconds after the start at which the message is published; 0 for a burst.
    dueMs: float }

/// Six headers of the kind a message envelope carries, the same on every broker.
let private headersOf (ty: EventType) (id: Guid) (corr: Guid) =
  [ "id", string id
    "message-type", ty.topic
    "content-type", "application/json"
    "source", ty.owner
    "correlation-id", string corr
    "sent-at", "2026-12-25T18:30:00.0000000+00:00" ]

let private make (rng: Random) (ty: EventType) (user: int) (dueMs: float) =
  // Ids are random, not drawn from the seeded generator: two plans with one seed would share
  // ids, and the broker drops a resend of an id it has seen (deduplication window).
  let id = Guid.NewGuid()

  { ty = ty
    id = id
    headers = headersOf ty id (Guid.NewGuid())
    body = ty.body rng user
    dueMs = dueMs }

let private pickWeighted (rng: Random) =
  let total = Types |> List.sumBy _.weight
  let mutable n = rng.Next total

  Types
  |> List.find (fun t ->
    n <- n - t.weight
    n < 0)

/// `rate` messages per second for `seconds`, mixed by `weight`.
let steadyPlan (rate: int) (seconds: int) =
  let rng = Random 7

  [| for i in 0 .. rate * seconds - 1 -> make rng (pickWeighted rng) (rng.Next(1, 50000)) (float i * 1000.0 / float rate) |]

/// A burst: a tiny message for each of `users`, each followed by a large one.
let burstPlan (users: int) =
  let rng = Random 11

  [| for u in 1..users do
       yield make rng Tiny u 0.0
       yield make rng Large u 0.0 |]

type MixedScenario =
  { id: string
    plan: Planned[]
    /// Subscriptions with no consumer while the plan is published; consumed afterwards.
    offline: string list }

// ---- running ----

/// Counts deliveries of one subscription.
type private Deliveries(expected: int) =
  let all = TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously)
  let mutable count = 0
  let mutable lastTs = 0L

  do
    if expected = 0 then
      all.SetResult()

  member _.On(_: int64) =
    let n = Interlocked.Increment &count

    if n = expected then
      lastTs <- Stopwatch.GetTimestamp()
      all.TrySetResult() |> ignore

  member _.All = all.Task
  member _.Count = count
  member _.LastTs = lastTs

let private expectedFor (plan: Planned[]) (sub: string) =
  plan |> Array.sumBy (fun p -> if List.contains sub p.ty.subscribers then 1 else 0)

/// Publishes `items` in order, each no earlier than its due time, with at most `window`
/// unconfirmed. Returns the number of failed publishes; confirm latencies go to `lat`.
let private sendLoop (pub: IPublisher) (items: (int * Planned)[]) (window: int) (start: int64) (lat: float[]) =
  task {
    use sem = new SemaphoreSlim(window, window)
    let pending = ref items.Length
    let errors = ref 0
    let finished = TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously)

    if items.Length = 0 then
      finished.SetResult()

    for idx, p in items do
      let ahead = p.dueMs - elapsedMs start

      if ahead > 1.0 then
        do! Task.Delay(int ahead)

      do! sem.WaitAsync()
      let t0 = Stopwatch.GetTimestamp()
      let t = pub.PublishEvent(p.ty.topic, p.id, p.headers, p.body)

      t.ContinueWith(
        (fun (t: Task) ->
          lat[idx] <- elapsedMs t0

          if t.IsFaulted then
            if Interlocked.Increment &errors.contents = 1 then
              log $"first publish error: {t.Exception.InnerException.Message}"

          sem.Release() |> ignore

          if Interlocked.Decrement &pending.contents = 0 then
            finished.TrySetResult() |> ignore),
        TaskContinuationOptions.ExecuteSynchronously
      )
      |> ignore

    do! finished.Task
    return errors.Value
  }

/// Consumers per subscription while the plan runs: two instances of each service.
let ConsumersPerSub = 2

/// The Arteria client's default window (max_inflight) and batch size.
let PublishWindow = 256

let runMixed (kind: Kind) (run: int) (sampler: SamplerHandle) (ws: MixedScenario) =
  task {
    let subs = [ SubA; SubB ]
    let pubNames = [ PubA; PubB ]
    let bindings = [ for s in subs -> s, [ for t in Types do if List.contains s t.subscribers then t.topic ] ]

    do! declareTopology kind (Types |> List.map _.topic) bindings

    let binding s =
      bindings |> List.find (fun (name, _) -> name = s) |> snd

    let plan = ws.plan
    let maxBody = plan |> Array.map _.body.Length |> Array.max
    let avgBody = plan |> Array.averageBy (fun p -> float p.body.Length) |> int
    // Two publishing connections. The Arteria client batches by count, so a publisher
    // is told the largest body to keep a batch under the broker's frame limit.
    let dummy = { topic = ""; subscription = ""; topics = [] }
    let! pubs = Task.WhenAll [ for i, _ in List.indexed subs -> publisher kind dummy maxBody i ]

    let online = subs |> List.filter (fun s -> not (List.contains s ws.offline))
    let counters = dict [ for s in subs -> s, Deliveries(expectedFor plan s) ]

    let! cons =
      Task.WhenAll
        [ for s in online do
            for i in 0 .. ConsumersPerSub - 1 -> task {
              let! c = consumer kind { dummy with subscription = s; topics = binding s } i
              return s, c
            } ]

    let sc =
      { id = ws.id
        publishers = subs.Length
        window = PublishWindow
        consumers = cons.Length
        messages = plan.Length
        size = avgBody
        drain = false }

    let phase = if cons.Length > 0 then "publish+consume" else "publish"
    let lat = Array.zeroCreate<float> plan.Length
    do! Task.Delay 1000

    let! main =
      measure kind run sampler sc phase (fun () ->
        task {
          let t0 = Stopwatch.GetTimestamp()

          for s, c in cons do
            do! c.Start counters[s].On

          let! errors =
            Task.WhenAll
              [ for i, o in List.indexed pubNames ->
                  let items = plan |> Array.indexed |> Array.filter (fun (_, p) -> p.ty.owner = o)
                  sendLoop pubs[i] items PublishWindow t0 lat ]

          let publishS = elapsedMs t0 / 1000.0
          let errors = Array.sum errors

          if errors = 0 then
            for s in online do
              do! counters[s].All.WaitAsync Timeout
          else
            log $"{errors} publishes failed"
            do! Task.Delay 5000

          let last = online |> List.map (fun s -> counters[s].LastTs) |> List.max

          return
            { NoWork with
                messages = plan.Length
                publishS = publishS
                consumeS = float (last - t0) / float Stopwatch.Frequency
                confirms = lat
                errors = errors
                delivered = online |> List.sumBy (fun s -> counters[s].Count) }
        })

    do! disposeAll pubs
    do! disposeAll (cons |> Array.map snd)

    if ws.offline.IsEmpty then
      return [ main ]
    else
      let! drainers =
        Task.WhenAll
          [ for s in ws.offline do
              for i in 0 .. DrainConsumers - 1 -> task {
                let! c = consumer kind { dummy with subscription = s; topics = binding s } (100 + i)
                return s, c
              } ]

      let backlog = ws.offline |> List.sumBy (fun s -> expectedFor plan s)
      do! Task.Delay 1000

      let! drain =
        measure kind run sampler { sc with consumers = DrainConsumers } "drain" (fun () ->
          task {
            let t0 = Stopwatch.GetTimestamp()

            for s, c in drainers do
              do! c.Start counters[s].On

            for s in ws.offline do
              do! counters[s].All.WaitAsync Timeout

            let last = ws.offline |> List.map (fun s -> counters[s].LastTs) |> List.max

            return
              { NoWork with
                  messages = backlog
                  consumeS = float (last - t0) / float Stopwatch.Frequency
                  delivered = ws.offline |> List.sumBy (fun s -> counters[s].Count) }
          })

      do! disposeAll (drainers |> Array.map snd)
      return [ main; drain ]
  }
