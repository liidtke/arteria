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

- `Conn` is the single connection: `HELLO`/`WELCOME`, request/reply correlation, heartbeats,
  and `next_delivery` with a timeout. `Client` wraps it with reconnects.
- `Client` is linear. Declarations and consumers are remembered and replayed on every new
  connection. The connection follows `Config.nodes` in order and waits with exponential backoff
  (`reconnect_min_ms` doubling to `reconnect_max_ms`).
- `publish` sends one message and returns after `CONFIRM`; a refusal fails with
  `Error.Broker`. `publish_batch` splits an explicit batch into `PUBLISH` frames of at most
  `Config.max_batch` messages, keeps up to the broker's `max_inflight` messages unconfirmed and
  collects the per-message `Outcome`s in order. `publish` and declares fail at once during the
  reconnect backoff, so an outbox can keep the message; `next_delivery` waits through reconnects
  and returns `None` when its timeout passes.
- After `next_delivery`, settle the delivery with `ack`, `nack` (retry or dead-letter) or
  `extend`, and change a consumer's window with `credit`.
- `Client.send` publishes a message with a fresh v7 id and default headers; `Client.take_error`
  drains `corr = 0` broker errors such as a refused `ACK`.

Not done yet: collecting concurrent single-message `publish` calls into shared frames (the
explicit `publish_batch` is the current form), a `works.events.Arteria` layer and the
`works/blood` integration tests. The works package cannot depend on `arteria.client` across
workspaces yet; it needs the client published through a `.Git` package source.

## Tests

```sh
blood test client/blood                              # unit tests; live tests skip
ARTERIA_TEST=127.0.0.1:5680 blood test client/blood  # against a running broker (see the root README)
```
