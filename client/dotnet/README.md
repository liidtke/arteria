# Arteria .NET clients

`Arteria.Client` is the F# client; `Arteria.Wolverine` is a Wolverine 6.63 transport on top of it. Both target `net10.0`.

## Arteria.Client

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

- Concurrent `PublishAsync` calls share one `PUBLISH` frame, up to the broker's `max_inflight`. "Stored" means written (the broker's default `sync = "interval"`, fsynced within 100 ms) or fsynced before the confirm (`sync = "group"`).
- While the broker is unreachable, `PublishAsync` fails at once with `BrokerError`, so a caller with an outbox can keep the message. It does not wait for the reconnect.
- After a reconnect the client declares again what it declared and subscribes again. Deliveries of the lost connection come back from the broker as new attempts.
- In a `SubscribeAsync` handler, raise `DeadLetter reason` to dead-letter a message instead of retrying it.
- For a cluster, set `nodes = [ "10.0.0.1:5680"; "10.0.0.2:5680" ]`. The client connects to one node, starting at a random one, and moves to the next only when the connection fails or the node shuts down; it waits `reconnectMin` (doubling to `reconnectMax`) after every node failed once in a row. Any node serves every request.
- `Consume`, `AckAsync`, `NackAsync` and `ExtendAsync` are the manual form, used by the Wolverine transport.

## Arteria.Wolverine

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

## Tests

```sh
dotnet test                                  # codec tests; live tests skip
ARTERIA_TEST=127.0.0.1:5680 dotnet test      # against a running broker (see the root README for its config)
```
