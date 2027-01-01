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
  `heartbeat_ms = 0`); writes use `write_timeout_ms` on both plain TCP and TLS. Unsolicited
  `DELIVER` frames pumped while another request waits are buffered in order up to
  `Config.max_pending_deliveries` (default 4096). Exceeding the cap marks the connection broken
  and fails with `Error.Protocol` instead of dropping or ACKing anything; the unacknowledged
  deliveries are redelivered by the broker after reconnect. `Client` wraps the connection with
  reconnects and jittered exponential backoff.
- `Client` is linear. Declarations and consumers are remembered and replayed on every new
  connection: all declaration frames are pipelined with distinct correlation ids before their
  replies are awaited, then all consumer subscriptions are pipelined after the declarations
  succeed. Repeating an identical declaration is a no-op, so it neither grows the replay list nor
  sends a duplicate frame. The client starts at a random node in `Config.nodes` and rotates to the next on a
  dropped connection or `CLOSE(ShuttingDown)`/`CLOSE(Busy)`, with exponential backoff
  (`reconnect_min_ms` doubling to `reconnect_max_ms`). `Busy` and `Full` broker errors are
  retryable and reconnect/rotate with that same backoff (a single node backs off instead of
  spinning). `declare_topic_with` sets `max_bytes`,
  `max_age_ms` and `min_age_ms` (the retention floor that keeps sealed segments for replay even
  after every subscription ACKs them). `declare_topics` takes a slice of `TopicSpec` and pipelines
  every unseen declaration in one write (remembered for replay; a broker refusal rolls the batch
  back while a transport failure keeps it queued). `Client.poll_keepalive` is a non-blocking pump for idle
  loops: it drains ready frames (answering broker `PING`s, buffering deliveries and recording
  `corr = 0` errors), drops a dead connection with the normal backoff, and tries one reconnect
  once the backoff deadline has elapsed; it never fails.
- `publish` sends one message and returns after `CONFIRM`; a refusal fails with
  `Error.Broker`. `publish_batch` / `publish_batch_ref` split an explicit batch into `PUBLISH`
  frames of at most `Config.max_batch` messages and the broker's `max_frame` encoded bytes
  (refusing a single oversized message before sending anything), keep up to the broker's
  `max_inflight` messages unconfirmed and collect the per-message `Outcome`s in order. The
  `_ref` variant borrows `[Message]` and encodes straight from the caller's slice without copying
  bodies, so a failed attempt can reuse the same messages for a retry. `publish` and declares
  fail at once during the reconnect backoff, so an outbox can keep the message; `next_delivery`
  waits through reconnects and returns `None` when its timeout passes.
- After `next_delivery`, settle the delivery with `ack`, `nack` (retry or dead-letter) or
  `extend`, and change a consumer's window with `credit`. Delivery tags are scoped to the
  connection generation that delivered them: `ack`/`ack_many`/`nack`/`extend` only accept tags
  still outstanding on the current connection and fail with a retryable `Closed` error for
  stale or unknown tags instead of dialing a new connection and reusing an old numeric tag.
  For a generation-bound handle use `next_delivery_bound` with `ack_bound`/`nack_bound`/
  `extend_bound` (or the `*_at(generation, tag, ...)` variants); a delivery from an old
  connection is refused even when a new connection has a tag with the same number. Outstanding
  tags are forgotten whenever the connection drops or reconnects.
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
