# Arteria .NET clients

Feature-matched F# and C# clients for Arteria, both targeting `net10.0` with the same wire
protocol and Wolverine 6.63 transport:

- **F#:** `Arteria.Client` and `Arteria.Wolverine`
- **C#:** `Arteria.Client.CSharp` and `Arteria.Wolverine.CSharp` (namespaces `Arteria` and `Arteria.Wolverine`, no F# types in the public API)

Both share the same `testdata/frames` golden-file contract; a protocol change updates
`Wire.fs`, `Wire.cs`, `wire/`, and the golden frames together.

## F# Arteria.Client

```fsharp
let client =
  new ArteriaClient(
    { ClientOptions.Default with
        connection = { ConnectionOptions.Default with host = "127.0.0.1"; port = 5680; name = "works-app"; token = token } })

do! client.StartAsync()                       // waits for the first connection; reconnects on its own after
do! client.DeclareTopicAsync("PaymentConfirmed")
do! client.DeclareSubscriptionAsync("works-accounting", [ "PaymentConfirmed" ])

let! outcome = client.PublishAsync("PaymentConfirmed", body, key = "org-2")   // returns once the broker stored it

do! client.SubscribeAsync("works-accounting", 32u, fun d -> task { ... })     // ack on success, retry on exception
```

- Concurrent `PublishAsync` calls are batched into `PUBLISH` frames and pipelined up to the broker's `max_inflight`, so multiple frames can be waiting for confirms at once and share one broker fsync. `PublishBatchAsync` sends an explicit ordered batch and returns the broker's outcomes in message order; a refused message has a non-zero `code`. "Stored" means written (the broker's default `sync = "interval"`, fsynced within 100 ms) or fsynced before the confirm (`sync = "group"`).
- `DeclareTopicAsync` has overloads for `partitions` and for explicit `maxBytes`, `maxAgeMs` and `minAgeMs` (the retry/replay retention floor); `DeclareSubscriptionAsync` also has C#-friendly overloads taking any `IEnumerable<string>`.  `Connection` treats `CLOSE(Busy)` like `CLOSE(ShuttingDown)`: the client rotates to the next node in `nodes` and replays declarations and consumers.
- While the broker is unreachable, `PublishAsync` fails at once with `BrokerError`, so a caller with an outbox can keep the message. It does not wait for the reconnect.
- After a reconnect the client declares again what it declared and subscribes again. Deliveries of the lost connection come back from the broker as new attempts.
- In a `SubscribeAsync` handler, raise `DeadLetter reason` to dead-letter a message instead of retrying it.
- For a cluster, set `nodes = [ "10.0.0.1:5680"; "10.0.0.2:5680" ]`. The client connects to one node, starting at a random one, and moves to the next only when the connection fails or the node shuts down; it waits `reconnectMin` (doubling to `reconnectMax`) after every node failed once in a row. Any node serves every request.
- `Consume`, `AckAsync`, `NackAsync` and `ExtendAsync` are the manual form, used by the Wolverine transport.
- **Several subscriptions on one connection:** calling `SubscribeAsync`/`Consume` for different subscription names attaches to each of them on the same connection. Every subscription has its own credit window, retry policy, mode and lag, and all of them are replayed after a reconnect. This is how one message type gets a different credit: give it a dedicated subscription, separate from the default one. For example, a default subscription for `LogCreated` with credit 8 and a dedicated one for `UserCreated` with credit 64:

  ```fsharp
  do! client.DeclareSubscriptionAsync("app-default", [ "LogCreated" ])
  do! client.DeclareSubscriptionAsync("app-user", [ "UserCreated" ])

  do! client.SubscribeAsync("app-default", 8u, handleLog)
  do! client.SubscribeAsync("app-user", 64u, handleUser)
  ```

  Leave `UserCreated` out of `app-default` to make it the global subscription for every other type: a topic bound to two subscriptions is delivered to both (fanout), each with its own credit and dead-letter state, so both would see every `UserCreated` only if two independent handlers should receive it. The credit windows are independent (up to the sum of both in flight); the broker caps each at `max_credit` (default 1024). Declare `mode` and `retry` (`max_attempts`, backoff, lease) per subscription too. With manual `Consume`, route each delivery by `d.subscription`; delivery tags are unique per connection, so `AckAsync`, `NackAsync` and `ExtendAsync` work across all subscriptions. `CREDIT` can be changed per subscription (the F# client currently sets credit at subscribe time and replays it on reconnect).
- `Arteria.Wolverine` supports several named subscriptions in one host with `AddSubscription` (each with its own credit, mode and retry policy), or one subscription per host as a separate service; see below.
- **TLS:** set `tls = true` on `ConnectionOptions` (F#) / `Tls = true` (C#) to connect with TLS 1.3 via `SslStream`. Set `caFile`/`CaFile` to a PEM trust bundle when the broker certificate is not from an OS-trusted CA (empty uses the OS store) and `serverName`/`ServerName` when the certificate name differs from `host`. Live tests enable TLS when `ARTERIA_TEST_TLS_CA` is set (and optionally `ARTERIA_TEST_TLS_SERVER_NAME`).

## F# Arteria.Wolverine

```fsharp
opts.UseArteria(fun a ->
  a.Client <- { ClientOptions.Default with connection = { ConnectionOptions.Default with port = 5680; token = token } })
|> ignore
```

- **Sending:** a message type the app has no handler for is published to the topic named after its Wolverine message type name (characters outside `[A-Za-z0-9._-]` become `_`). Topic endpoints are inline and carry a conventional subscription, so `AllSenders` policies apply to them; a send waits for the broker's confirm, and a broker failure reaches Wolverine's sending failure policies (and `BrokerOutbox` in Works).
- **Receiving:** the app gets one subscription named after `WolverineOptions.ServiceName` (or `SubscriptionName`), bound to the topic of every type it handles. Every instance of the app shares it, so each message reaches one instance.
- The subscription endpoint processes inline: the ack follows the handler. Parallelism comes from `Credit` (default 64).
- **Failures:** when Wolverine gives up on a message (its default is at the first exception), the transport hands it back to the broker for a retry under `Retry`, and the broker dead-letters it after `max_attempts`. Set `RetryInBroker <- false` to dead-letter at once. Raising `Arteria.DeadLetter` always dead-letters.
- Message ids are the Wolverine envelope ids, so the broker drops resends of the same envelope within its deduplication window.
- **Incoming hook:** set `a.TransformDelivery <- Func<Delivery, Task<Delivery>>(fun d -> task { ... })` to hydrate or rewrite a delivery (for example CDC `ref` payloads from KV) before Wolverine maps and dispatches its envelope. The default returns the delivery unchanged.

### Several subscriptions in one host

Give one message type its own subscription (and credit, mode and retry policy) with
`AddSubscription`. Handled types not listed in any named subscription stay on the default
subscription (`ServiceName`/`SubscriptionName`):

```fsharp
opts.UseArteria(fun a ->
  a.SubscriptionName <- "works-app"          // default for unlisted handled types
  a.Credit <- 8u
  a.AddSubscription("works-app-user", fun s ->
    s.Credit <- 64u                          // unset Mode/Retry/Credit inherit a's values
    s.Mode <- Mode.Shared
    s.Retry <- { Retry.Default with maxAttempts = 10us; minMs = 200u; maxMs = 10_000u }
    s.MessageTypes.Add(typeof<UserCreated>)))
|> ignore
```

- Each named subscription is its own broker subscription: a separate credit window, retry
  policy, mode, lag, dead-letter topic (`$dlq.<subscription>`) and cluster credit split. All of
  them share the transport's one client connection, topic declarations, `Partitions`,
  `RetryInBroker` and `TransformDelivery`.
- A handled type listed in two named subscriptions fails at startup; so does naming a type the
  host has no handler for.
- All instances of an app must use the same subscription names and settings, so they share and
  compete on the same broker subscriptions. The token's `consume` ACL must include every
  subscription name the host uses (for example `consume = ["works-app", "works-app-user"]`).
- A new subscription starts at the end of each topic it binds when the broker first creates it;
  start/declare the host before publishing messages it must receive, or declare the
  subscriptions statically in `arteria.toml`.

### One subscription per host (separate groups)

The simpler deployment when a type can live in its own service: run one Wolverine host per
subscription, with its own `ServiceName` (which becomes the subscription name), `Credit`,
handlers and deployment scale. No extra transport feature is needed:

```fsharp
// Default group: handles everything except UserCreated.
opts.ServiceName <- "works-app"
opts.Discovery.DisableConventionalDiscovery() |> ignore
opts.Discovery.IncludeType<LogCreatedHandler>() |> ignore
opts.UseArteria(fun a ->
  a.Credit <- 8u
  a.Client <- ...) |> ignore

// Dedicated group: handles only UserCreated, with its own credit.
opts.ServiceName <- "works-app-user"
opts.Discovery.DisableConventionalDiscovery() |> ignore
opts.Discovery.IncludeType<UserCreatedHandler>() |> ignore
opts.UseArteria(fun a ->
  a.Credit <- 64u
  a.Client <- ...) |> ignore
```

- Do not register the special type's handler in the default host, otherwise Wolverine also binds
  that type to the default subscription and both groups receive every message. The default host
  can still publish `UserCreated`: with no local handler, the routing convention publishes it to
  the `UserCreated` topic, where the dedicated host consumes it.
- Filter handler discovery in each host (`DisableConventionalDiscovery` + `IncludeType`, or
  separate assemblies) so handlers do not leak into the wrong group.
- Each host gets independent credit, mode, retry, dead-letter topic, lag, metrics, scaling and
  failure isolation. Every replica of a group uses the same `ServiceName`/`SubscriptionName`;
  never include a process/instance id, or every replica gets its own subscription and every
  message fans out to all of them.
- Same start-up rule as above: a new subscription begins at the end of the topic's log.

Choose one host with `AddSubscription` when the groups must share one process, DI container and
deployment; choose one host per subscription when the special type deserves its own service,
scale or failure domain.

## C# Arteria.Client.CSharp

```csharp
await using var client = new ArteriaClient(new ClientOptions
{
    Connection = new ConnectionOptions
    {
        Host = "127.0.0.1", Port = 5680, Name = "works-app", Token = token,
    },
    Nodes = { "arteria-1:5680", "arteria-2:5680" }, // random start, rotates on failure/CLOSE(Busy)
});

await client.StartAsync();                          // waits for the first connection; reconnects afterwards
await client.DeclareTopicAsync("PaymentConfirmed", 0, 0, 0, 86_400_000);
await client.DeclareSubscriptionAsync("works-accounting", new[] { "PaymentConfirmed" });
var outcome = await client.PublishAsync("PaymentConfirmed", body, key: "org-2");
var outcomes = await client.PublishBatchAsync(messages); // ordered chunks, broker outcome per message
await client.SubscribeAsync("works-accounting", 32, async delivery =>
{
    // return normally -> ACK; throw new DeadLetterException(reason) -> dead-letter;
    // any other exception -> retry NACK under the subscription policy
    await HandleAsync(delivery.Body);
});
await client.AckAsync(tag);
await client.NackAsync(tag, deadLetter: false, reason: "try later");
await client.ExtendAsync(tag, TimeSpan.FromSeconds(60));
```

- The C# wire types live in `Arteria.Wire` (`Frame`, `Body`, `Message`, `Delivery`, `Id`, `Mode`, `Retry`, `Outcome`) and the reconnecting client in `Arteria` (`ArteriaClient`, `ClientOptions`, `ConnectionOptions`, `BrokerException`, `DeadLetterException`).
- Feature parity with F#: pipelined concurrent publishes up to `max_inflight`, ordered `PublishBatchAsync`, `min_age_ms` topic declarations, multiple named subscriptions on one connection, retries/backoff, multi-node rotation on failure/`CLOSE(Busy)`, manual `Consume`/`AckAsync`/`NackAsync`/`ExtendAsync`, and `SubscribeAsync` automatic settling.
- No F# `option`/`list` types appear in C# signatures.

## C# Arteria.Wolverine.CSharp

```csharp
opts.UseArteria(a =>
{
    a.SubscriptionName = "works-app";
    a.Credit = 64;
    a.Client = new ClientOptions
    {
        Connection = new ConnectionOptions { Host = "127.0.0.1", Port = 5680, Name = "works-app", Token = token },
        Nodes = { "arteria-1:5680", "arteria-2:5680" },
    };
    a.AddSubscription("works-app-user", s =>
    {
        s.Credit = 64;
        s.Mode = Mode.Shared;
        s.Retry = new Retry(10, Backoff.Exponential, 200, 10_000, 0);
        s.MessageTypes.Add(typeof(UserCreated));
    });
});
```

- Mirrors F# `UseArteria`: conventional topic/type routing, named subscriptions, inline sends that
  wait for `CONFIRM`, broker-owned retries with `RetryInBroker`, `DeadLetterException`, headers,
  and `TransformDelivery`/topic-type hooks for optional payload hydration before dispatch.
- `ArteriaOptions.MapTypeToTopic` / `MapTopicToType` let an extension package (for example CDC
  hydration) associate topics with message types without changing the generic transport.
- Throwing `DeadLetterException` (F# `DeadLetter`) dead-letters; `RetryInBroker = false` dead-letters
  any terminal failure instead of returning it to the broker retry policy.

## Tests

```sh
dotnet test                                  # F# + C# codec/loopback tests; live tests skip
ARTERIA_TEST=127.0.0.1:5680 dotnet test      # against a running broker (see the root README for its config)
ARTERIA_TEST=localhost:15680 ARTERIA_TEST_TLS_CA=/etc/arteria/tls/ca.crt dotnet test   # native TLS
```
