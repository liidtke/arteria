# Arteria wire protocol, version 1

Status: normative. The codec in `wire/` implements this document; `testdata/frames/` holds golden frames every client must encode and decode byte for byte.

## Transport

TCP, default port `5680`. The client sends `HELLO` first; the broker answers `WELCOME` or `ERROR` and closes. Every other frame before `WELCOME` is a protocol error.

## Frame

```
len   u32   bytes after this field (kind + corr + payload), at least 5
kind  u8
corr  u32   correlation id chosen by the sender of a request; 0 = no reply wanted
payload
```

All integers are big-endian. Before `WELCOME` a frame may be at most 64 KiB; afterwards at most `max_frame` from `WELCOME`. A longer `len` is answered with `ERROR(TooLarge)` and the connection is closed.

## Encodings

| Name | Layout |
| --- | --- |
| `u8` `u16` `u32` `u64` | big-endian unsigned |
| `str` | `u16` byte length, then UTF-8 bytes |
| `bytes` | `u32` byte length, then bytes |
| `id` | 16 raw bytes (a UUID in network byte order) |
| `headers` | `u16` count, then `count` pairs of `str` key and `str` value |
| `list<T>` | `u16` count, then `count` items |

Names (topics, subscriptions) match `[A-Za-z0-9_-][A-Za-z0-9._-]{0,199}`: they never start with `.`. Names starting with `$` are reserved for the broker (`$dlq.<subscription>`, `$redrive.<subscription>`).

## Replies

A request with `corr != 0` gets exactly one reply with the same `corr`: `OK`, `ERROR`, or the reply named in its row below. With `corr == 0` the broker sends nothing on success and `ERROR` with `corr = 0` on failure. `DELIVER` and broker-initiated `PING` use `corr = 0` (for `PING`, the peer answers `PONG` with the same `corr`).

## Frames

| Kind | Name | Direction | Payload |
| --- | --- | --- | --- |
| `0x01` | `HELLO` | C -> B | `version u16`, `features u64`, `name str`, `token str` |
| `0x02` | `WELCOME` | B -> C | `version u16`, `features u64`, `max_frame u32`, `max_inflight u32`, `heartbeat_ms u32` |
| `0x03` | `OK` | B -> C | empty |
| `0x04` | `ERROR` | B -> C | `code u16`, `text str` |
| `0x05` | `PING` | both | empty |
| `0x06` | `PONG` | both | empty |
| `0x07` | `CLOSE` | both | `code u16`, `text str` (`code 0` is a normal close) |
| `0x10` | `DECLARE_TOPIC` | C -> B | `name str`, `partitions u16`, `max_bytes u64`, `max_age_ms u64`, `min_age_ms u64` |
| `0x11` | `DECLARE_SUBSCRIPTION` | C -> B | `name str`, `topics list<str>`, `mode u8`, `retry Retry` |
| `0x20` | `PUBLISH` | C -> B | `list<Message>`; reply `CONFIRM` |
| `0x21` | `CONFIRM` | B -> C | `list<Outcome>`, one per message, same order |
| `0x30` | `SUBSCRIBE` | C -> B | `subscription str`, `credit u32` |
| `0x31` | `CREDIT` | C -> B | `subscription str`, `credit u32` (replaces the window) |
| `0x32` | `DELIVER` | B -> C | `Delivery` |
| `0x33` | `ACK` | C -> B | `tags list<u64>` |
| `0x34` | `NACK` | C -> B | `tag u64`, `action u8`, `delay_ms u32`, `reason str` |
| `0x35` | `EXTEND` | C -> B | `tag u64`, `lease_ms u32` |
| `0x36` | `UNSUBSCRIBE` | C -> B | `subscription str` |
| `0x40` | `PEER_SUBSCRIBE` | C -> B | `consumer u32`, `subscription str`, `credit u32` (peer links only) |
| `0x41` | `PEER_CREDIT` | C -> B | `consumer u32`, `credit u32` (replaces the window; peer links only) |
| `0x42` | `PEER_UNSUBSCRIBE` | C -> B | `consumer u32` (peer links only) |
| `0x43` | `PEER_DELIVER` | B -> C | `consumer u32`, `Delivery` (peer links only) |
| `0x44` | `PEER_BLOCKED` | B -> C | `consumer u32` (peer links only) |

In `DECLARE_TOPIC`, `partitions`, `max_bytes`, `max_age_ms` and `min_age_ms` of `0` mean the broker default. `min_age_ms` keeps sealed segments for replay until their newest record is that old, even after every bound subscription has acknowledged them; `max_age_ms` still force-expires older segments. A client that receives `CLOSE(Busy)` or `CLOSE(ShuttingDown)` moves to the next node in its configured node list and replays its declares and subscriptions there.

### Records

```
Retry    = max_attempts u16, backoff u8, min_ms u32, max_ms u32, lease_ms u32
Message  = topic str, key str, id id, headers headers, body bytes
Outcome  = code u16, partition u16, offset u64
Delivery = tag u64, subscription str, topic str, partition u16, offset u64, attempt u16,
           timestamp_ms u64, id id, key str, headers headers, body bytes
```

- `mode`: `0` shared, `1` ordered.
- `backoff`: `0` exponential (doubling from `min_ms` to `max_ms`, with jitter), `1` fixed (`min_ms`). Any `Retry` field set to `0` means the broker default.
- `action`: `0` retry (after `delay_ms`, or the subscription's backoff when `0`), `1` dead-letter now.
- An empty `key` means no key (round-robin partition).
- `Outcome.code` is `0` when the message is stored; otherwise it is an error code and `partition` and `offset` are `0`. A repeated message `id` within the deduplication window gets the original outcome.
- `Delivery.tag` is unique per connection; `attempt` starts at `1`.
- A client connection may subscribe to several subscriptions at once. Each `SUBSCRIBE` attaches it as a consumer with its own credit window; `CREDIT` and `UNSUBSCRIBE` name the subscription. Repeating `SUBSCRIBE` for the same subscription replaces its window, as `CREDIT` does.
- `credit` in `SUBSCRIBE`, `CREDIT`, `PEER_SUBSCRIBE` and `PEER_CREDIT` counts as at most the broker's `max_credit` (default 1024): the broker never has more unacked deliveries out to one consumer than that.
- Under `sync = "group"`, a message whose fsync failed gets `Internal` in its `Outcome`; the other messages of the `PUBLISH` keep their own outcomes. The message is not stored and its id is forgotten, so a resend stores it.

## Error codes

| Code | Name | Meaning |
| --- | --- | --- |
| 1 | `Protocol` | malformed frame, unknown kind, frame out of order |
| 2 | `UnsupportedVersion` | the broker does not speak the `HELLO` version |
| 3 | `Unauthorized` | unknown or missing token |
| 4 | `Denied` | the token's ACL does not allow it |
| 5 | `UnknownTopic` | |
| 6 | `UnknownSubscription` | |
| 7 | `Conflict` | a declare differs from the existing definition |
| 8 | `Full` | topic `max_bytes` reached or disk below the free-space watermark |
| 9 | `TooLarge` | frame or message over the limit |
| 10 | `Invalid` | a name or field value out of range |
| 11 | `UnknownTag` | the delivery tag is not in flight on this connection |
| 12 | `ShuttingDown` | the broker is stopping |
| 13 | `Internal` | broker bug or I/O failure |
| 14 | `Busy` | the node is overloaded (for example at `max_connections` or above the disk-free watermark); clients move to the next node in `nodes` (also sent as `CLOSE(Busy)`) |

## Features

`features` is a bit set. Clients send `0`.

| Bit | Name | Meaning |
| --- | --- | --- |
| `0` (`0x1`) | `peer` | The connection is a peer link from another cluster node (`docs/cluster.md`). The broker accepts it only from a token with `peer = true` and answers `ERROR(Denied)` otherwise; its `WELCOME` sets the bit too. |

Unknown bits are ignored.

## Peer links

A peer link is a connection whose `HELLO` set `peer`; the connecting node plays the client. It carries the client frames plus the `PEER_*` frames, which are a protocol error on any other connection.

- A peer link holds many consumers. `consumer` is chosen by the connecting node and is unique on the link; a consumer belongs to the subscription named in its `PEER_SUBSCRIBE` until `PEER_UNSUBSCRIBE` or the link closes. Both release what it holds as failed deliveries, as `UNSUBSCRIBE` and a closed connection do.
- `PEER_SUBSCRIBE` with a known `consumer` replaces its window, like `PEER_CREDIT`. A window of `0` is allowed.
- Deliveries for a consumer come as `PEER_DELIVER`. Their tags are unique per link, so `ACK`, `NACK` and `EXTEND` work as on a client connection.
- `PEER_BLOCKED` says the broker has a message ready for `consumer` and no window left to send it. It is sent once, and again only after a later `PEER_SUBSCRIBE` or `PEER_CREDIT` for that consumer.
