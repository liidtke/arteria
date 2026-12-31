# Arteria Blood client

`client/blood` is the Blood package `arteria.client` for the Arteria wire protocol. It is
single-threaded: every call drives one connection, answering broker `PING`s and buffering
`DELIVER`s while a request waits for its reply.

```blood
let cfg = arteria.client.Config {
    nodes: [arteria.client.Address.parse("127.0.0.1:5680")?],
    name: "works-app",
    token: token,
}
let client = arteria.client.Client.new(cfg)
client.declare_topic("PaymentConfirmed", 0)?
client.declare_subscription("works-accounting", ["PaymentConfirmed"])?
let outcome = client.publish(arteria.wire.Message {
    topic: "PaymentConfirmed",
    id,
    body: std.bytes.of_str(json),
})?
client.subscribe("works-accounting", 32)?
let next = client.next_delivery(.Some(1_000))?
arteria.client.Client.close(move client)
```

For native TLS set `tls = true`, optionally `tls_ca` (PEM trust bundle, empty for system
roots) and `tls_server_name` on `Config`, and provide `tls.Unaudited` at the program/test root
(alongside `std.sys.Host`). Blood TLS is pre-alpha and unaudited; see [`docs/tls.md`](../../docs/tls.md).

- `Conn` is the single connection: `HELLO`/`WELCOME`, request/reply correlation, heartbeats,
  and `next_delivery` with a timeout. Waits send a client `PING` after `heartbeat_ms` idle and
  fail if the broker stays silent for three heartbeats (or `read_timeout_ms` when
  `heartbeat_ms = 0`); writes use `write_timeout_ms` on both plain TCP and TLS. `Client` wraps
  it with reconnects and jittered exponential backoff.
- `Client` is linear. Declarations and consumers are remembered and replayed on every new
  connection. The client starts at a random node in `Config.nodes` and rotates to the next on a
  dropped connection or `CLOSE(ShuttingDown)`/`CLOSE(Busy)`, with exponential backoff
  (`reconnect_min_ms` doubling to `reconnect_max_ms`). `declare_topic_with` sets `max_bytes`,
  `max_age_ms` and `min_age_ms` (the retention floor that keeps sealed segments for replay even
  after every subscription ACKs them).
- `publish` sends one message and returns after `CONFIRM`; a refusal fails with
  `Error.Broker`. `publish_batch` splits an explicit batch into `PUBLISH` frames of at most
  `Config.max_batch` messages and the broker's `max_frame` encoded bytes (refusing a single
  oversized message before sending anything), keeps up to the broker's `max_inflight` messages
  unconfirmed and collects the per-message `Outcome`s in order. `publish` and declares fail at
  once during the reconnect backoff, so an outbox can keep the message; `next_delivery` waits
  through reconnects and returns `None` when its timeout passes.
- After `next_delivery`, settle the delivery with `ack`, `nack` (retry or dead-letter) or
  `extend`, and change a consumer's window with `credit`.
- `Client.send` publishes a message with a fresh v7 id and default headers; `Client.take_error`
  drains up to the 1024 newest `corr = 0` broker errors such as a refused `ACK`.
- **Several subscriptions on one connection:** `subscribe` can be called for several subscription
  names at once. Each has its own credit window, retry policy, mode and lag, and all are replayed
  after a reconnect. `next_delivery` returns deliveries from any of them: route by
  `delivery.subscription` and settle each with its tag (tags are unique per connection).
  `credit("name", n)` changes only that subscription's window. To give one message type a
  different credit, bind it to its own subscription instead of the default one:

  ```blood
  client.declare_subscription("app-default", ["LogCreated"])?
  client.declare_subscription("app-user", ["UserCreated"])?
  client.subscribe("app-default", 8)?
  client.subscribe("app-user", 64)?
  // next_delivery returns deliveries for both; check d.subscription before handling.
  ```

  To make `app-default` the global subscription for every other type, bind it to all topics except
  `UserCreated`. A topic bound to both subscriptions is delivered to both (fanout), each with its
  own credit and dead-letter state; keep the special topic out of the default subscription if only
  one handler should see it. Each credit is capped by the broker's `max_credit` (default 1024), and
  the connection can have up to the sum of both subscriptions' credits in flight. Declare `mode` and
  retry settings per subscription separately.

Not done yet: collecting concurrent single-message `publish` calls into shared frames (the
explicit `publish_batch` is the current form), a `works.events.Arteria` layer and the
`works/blood` integration tests. The works package cannot depend on `arteria.client` across
workspaces yet; it needs the client published through a `.Git` package source.

## Tests

```sh
blood test client/blood                              # unit tests; live tests skip
ARTERIA_TEST=127.0.0.1:5680 blood test client/blood  # against a running broker (see the root README)
```
