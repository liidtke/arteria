# Plan: Arteria message broker

Status: approved (decisions in section 8)
Date: 2026-12-25
Scope: a single-binary broker written in Blood, with feature-matched Blood, F# and C# client libraries, with enough features to replace RabbitMQ in `~/Projects/works`.

## 1. Goal

One static binary, one TOML file and one data directory. It must cover what Works uses RabbitMQ for today, with predictable behavior and bounded resources. It does not try to match RabbitMQ or SQS feature for feature.

### What Works needs (from the code today)

| Works today | Where | Arteria |
| --- | --- | --- |
| One durable fanout exchange per message type, conventional routing | `Works.App/Configurations.fs` (`UseConventionalRouting`), `works.events` in `works/blood` | A **topic** per message type |
| One durable queue per app, bound to the types it handles | Wolverine `AutoProvision`, `works.events.bind` | A **subscription** bound to topics |
| Publisher confirms | `PublisherConfirmationsEnabled`, `rabbitmq.Conn.confirm_select` | `PUBLISH` waits for `CONFIRM` after the record is durable |
| Manual ack; reject without requeue on handler failure | `works.events.listen` | `ACK`, `NACK` with retry policy and dead letter |
| Outbox when the broker is down | `Works.Data.MySql/BrokerOutbox.fs` | Kept as is. Broker-side deduplication by message id makes its resends harmless |
| Batching of `AssignmentEvent` (10 s window) | `Works.Teams/AssignmentEvents.fs` | Stays in Wolverine (local). Client-side batch fetch in the F# library if it ever crosses the broker |
| Local handlers, `InvokeAsync`, Wolverine control queues | Wolverine | Out of scope. Local messages never touch the broker |
| Talk between the Blood app and `Works.App.Accounting` | Open gap in `blood-app-rewrite-plan.md` (Wolverine envelope format) | Both sides use Arteria's own format, so the gap goes away |

## 2. Concepts

Five nouns, nothing else:

- **Message:** id (16 bytes, set by the producer), topic, optional key, headers (`str -> str`, small), body (bytes), timestamp.
- **Topic:** a named, append-only log split into a fixed number of **partitions** (default 1). Works uses the message type name (`PaymentConfirmed`).
- **Subscription:** a named, durable consumer group bound to one or more topics. Each subscription has its own delivery state, so one stored message fans out to every subscription at no extra storage cost.
- **Consumer:** a connection reading from a subscription with a credit window.
- **Dead letter topic:** `$dlq.<subscription>`, one per subscription.

No exchanges, virtual hosts, plugins, priorities or clustering.

### Fanout and competing consumers

A subscription is a consumer group. Every subscription bound to a topic gets each message (fanout). Inside one subscription, each message goes to one consumer (competing consumers). Running more instances of an app adds consumers to its subscription; it does not add a subscription.

```
topic PaymentConfirmed
  -> subscription works-app          -> Works.App instance 1  } one of them gets each message
                                     -> Works.App instance 2  }
  -> subscription works-accounting   -> Accounting instance 1    also gets every message
```

- If the instance holding a message dies or disconnects before it acks, the lease is released and another instance gets the message (3.1).
- In `ordered` mode, the instances split the partitions between them (3.2).
- Subscription names come from the app's name (`works-app`, `works-accounting`), never from a machine or instance id. A per-instance name would make each instance a separate subscription, and every instance would handle every message.

## 3. Design by key point

### 3.1 Delivery semantics

- **At-least-once** end to end. Exactly-once is not offered; handlers must stay idempotent, as they already must with RabbitMQ.
- **Publish:** the broker sends `CONFIRM(offset)` only after the record is on disk under the configured sync policy (3.4). A `REJECT(code)` is final for that publish (`Full`, `TooLarge`, `Denied`, `UnknownTopic`).
- **Producer deduplication:** the broker remembers message ids per topic for a window (default 10 min, bounded count). A repeated id gets the original `CONFIRM` and is not stored again. This turns outbox replays and client retries after a lost confirm into no-ops within the window.
- **Consume:** a delivery carries a delivery tag, attempt number and a lease (visibility timeout, default 30 s). The consumer answers with:
  - `ACK(tag)`: done.
  - `NACK(tag, delay?, reason)`: retry under the subscription's policy; `delay` overrides the backoff.
  - `NACK(tag, dead, reason)`: dead-letter now (poison message, validation failure).
  - `EXTEND(tag, ms)`: keep the lease for slow handlers.
- **Lease expiry and consumer disconnect** count as a failed attempt. A message that crashes its consumer every time still reaches the dead letter topic.

### 3.2 Ordering and partitioning

- Order is kept **per partition**. The partition is `xxh64(key) % partitions`; no key means round-robin.
- Partition count is fixed when the topic is created. Changing it means a new topic. This keeps "same key, same partition" true forever.
- Each subscription picks a mode:
  - **`shared`** (default): any consumer gets any message, up to its credit. Retries are not ordered. Highest throughput. Fits every Works handler today.
  - **`ordered`**: each partition is owned by one consumer at a time with one message in flight. A retrying message blocks its partition until it succeeds or is dead-lettered; then the partition moves on. Use with `key = organizationId` when per-tenant order matters.
- Partitions are assigned to consumers in `ordered` mode with sticky round-robin: consumers that attach together get the round-robin split, and a consumer joining or leaving moves only the partitions needed to even out the counts (`rebalance` in `broker/subs/sub.blood`). A partition moves only after its in-flight message is acked, nacked or its lease expires.

### 3.3 Backpressure and flow control

- **Consumers:** credit-based (like AMQP `qos` or AMQP 1.0 link credit). The broker never sends more than the granted credit of unacked deliveries. A slow consumer only grows its own subscription's lag; other subscriptions read the same log independently.
- **Producers:** the broker advertises `max_inflight` publishes per connection in `WELCOME`. Past that, it stops reading the socket, so TCP pushes back on the producer. The clients enforce the same window locally.
- **Disk limits:** each topic has `max_bytes`. A full topic rejects publishes with `Full`; it never deletes unacked data to make room. A global free-disk watermark (default 1 GiB) rejects all publishes with `Full` and is reported on `/ready`.
- **Memory limits:** caps on frame size (default 1 MiB body), per-connection buffers, connections and in-flight deliveries, plus `max_outbox_bytes` (default 8 MiB) high/low-water marks that pause reading a connection or peer link whose outbox is full. Every limit is a config key with a default; none grows without bound.

### 3.4 Durability, replication and fault tolerance

Storage:

```
data/
  topics/<topic>/<partition>/<base-offset>.log   records
  subs/<subscription>/state.snap                  last checkpoint of delivery state
  subs/<subscription>/state.log                   ack/nack/dead/lease records since the checkpoint
  topology.json                                   topics and subscriptions declared at run time
```

- Record: `len u32 | crc32c u32 | offset u64 | timestamp u64 | id [16] | key | headers | body` (layout in `broker/store/record.blood`). Segments roll at 64 MiB. Each file starts with a magic and a format version.
- Index: a sparse offset-to-position index per segment (one mark per `Options.index_every`, 1 KiB by default), kept in memory. When a segment seals, its marks, next offset, size and newest timestamp go to a `<base>.idx` summary (`broker/store/seal.blood`); open trusts a summary that matches its segment's size and scans only the last segment and segments without one, in 1 MiB chunks (`docs/performance-plan.md` 1.2).
- **Sync policy** per broker (overridable per topic):
  - `group`: batch fsyncs, one per poll batch or every 5 ms, then send the confirms for that batch.
  - `interval` (default): fsync every N ms; confirms go out on write. A power loss can drop the last N ms.
  - `none`: for tests and throwaway data.
- **Recovery:** read the last segment of each partition and truncate at the first bad CRC; replay `state.log` over `state.snap`. In-flight deliveries come back as ready with their attempt count kept. Acks are synced lazily, so a crash can redeliver an acked message; that is still at-least-once.
- **Retention:** a segment is deleted when every bound subscription has acked past it, or when it is older than the topic's `max_age` (default 7 days, reported in a `dropped_unacked` metric when it removes unacked messages).
- **Replication:** none in v1. One node, one disk. Fault tolerance comes from durable storage, fast restart, client reconnects and the Works outbox, which already covers a broker that is down. Backups: `arteria ctl snapshot` writes a consistent copy of the data directory.
- Later, not v1: a warm standby that pulls segments and state logs from the primary, with manual failover. Raft or any automatic failover is out of scope: it is where most broker complexity lives.

### 3.5 Consumer model and semantics

- Push with credit: `SUBSCRIBE(subscription, credit)`, the broker pushes `DELIVER` frames, each `ACK`/`NACK` returns one credit. `CREDIT(n)` changes the window.
- Competing consumers in `shared` mode, partition owners in `ordered` mode (3.2).
- **Retry policy** per subscription: `max_attempts` (default 5), backoff `exponential` from 1 s doubling to 5 min with jitter, or `fixed`. Retries stay in place in the log; the subscription keeps a timer heap of due offsets.
- **Dead letter:** after `max_attempts`, or on `NACK(dead)`, the message is appended to `$dlq.<subscription>` with headers `x-topic`, `x-partition`, `x-offset`, `x-attempts`, `x-reason`, `x-dead-at`, then acked in the source.
- **Redrive:** `arteria ctl dlq redrive <subscription> [--id ID | --all]` appends to `$redrive.<subscription>`, a topic only that subscription is bound to. Redriving never fans out to other subscriptions. `peek` and `purge` exist too.
- Heartbeats: `PING`/`PONG` both ways, default 10 s. Three missed beats close the connection and release its leases.

### 3.6 Operability

- One binary: `arteria serve [arteria.toml]` (or `$ARTERIA_CONFIG`), `arteria ctl ...`, `arteria tui [--admin ADDR:PORT] [--token TOKEN]`.
- **Topology** is declared in two ways that merge: statically in `arteria.toml`, or by clients at startup with idempotent `DECLARE_TOPIC` / `DECLARE_SUBSCRIPTION` (replaces Wolverine `AutoProvision`). A declare that conflicts with the existing definition (different partition count, mode) fails instead of silently changing it.
- **Admin HTTP** on its own port, bound to `127.0.0.1` by default: `/health`, `/ready` (disk watermark, recovery done) and `/metrics` (Prometheus) are open; `/api/topics`, `/api/subscriptions` (lag, in-flight, retrying, dead, consumers), `/api/clients` (open sessions and their subscriptions), `/api/logs` (bounded recent log history with count/level/grep filters), `/api/peek`, and POST `/api/redrive`, `/api/purge`, `/api/snapshot` need an admin token.
- `ctl` covers: list topics and subscriptions, show lag, connected clients, recent logs, peek a topic or DLQ, redrive, purge, snapshot, rotate tokens.
- `tui` is a client-side terminal dashboard over the admin API: Overview with published/delivered messages/s graphs, Topics and Queues with per-row sparklines and selected detail charts, Clients, Logs, and a virtual command line that runs `ctl` commands. Being client-side, it works over SSH or directly against a container's published admin port (details in `docs/admin.md`).
- Structured logs (`pkg/log`), one line per connection open/close, auth failure, declare, dead-letter and recovery step.
- Graceful shutdown on `SIGTERM`: stop accepting, stop delivering, wait for in-flight confirms up to a timeout, fsync, close.
- `Containerfile` and a `podman run` line next to `some-mariadb` in the Works `AGENTS.md`.

### 3.7 Security and auth

- **Auth:** `HELLO` carries a client name and a token. Tokens are random 32 bytes; the config stores their SHA-256 and the broker compares in constant time. Unauthenticated connections close after 5 s.
- **ACL per token:** `publish = ["Payment*", ...]`, `consume = ["works-app"]`, `admin = false`. Checked on every publish, subscribe and declare.
- **TLS:** Blood marks `pkg/tls` as unaudited and not for production. v1 listens on `127.0.0.1` or a private network by default; for traffic across hosts, run it behind WireGuard or a TLS terminator (stunnel). Native TLS is a config switch to add once `pkg/tls` is fit for production. The F# client supports TLS from the start, so turning it on later does not change client code.
- Input at the trust boundary: every frame length, string length and header count is bounded before allocation. Topic and subscription names match `[A-Za-z0-9_-][A-Za-z0-9._-]{0,199}`, so they are always safe file names. Maps keyed by client input use `std.SecureMap`.

### 3.8 Performance and efficiency

Targets to measure, not claims:

| Metric | Target |
| --- | --- |
| Publish throughput, 1 KiB, `group` sync, one NVMe disk | >= 20k msg/s per broker |
| Publish confirm latency, `group` sync | p99 < 10 ms |
| Idle memory | < 30 MiB RSS |
| Restart with 1 GiB of retained data | < 2 s to `/ready` |

Approach:

- One I/O thread on one `std.sys.Poll` queue (epoll on Linux), following `examples/kqueue_server.blood`. All broker state lives on that thread: no locks, and a deterministic order that tests can replay.
- Group commit amortizes fsync across a poll batch.
- Recent tail of each partition kept in a bounded in-memory cache (`tail_cache_bytes`, 128 KiB per partition by default); older reads use `pread` on the segment. Done after v1 (`docs/performance-plan.md` phase 3).
- Batch frames: `PUBLISH` and `ACK` accept several items per frame.
- Measure with `blood bench` and `blood profile` before optimizing. Move fsync to its own thread only if profiling shows the loop stalling on it. (Done after v1: topic fsyncs run on a flush thread, `docs/performance-plan.md` 2.2.)

### 3.9 Schema and evolution

- The broker never parses bodies. `content-type` and `type` headers travel as given.
- Clients default to JSON: `System.Text.Json` with the same `JsonFSharpOptions` Works uses (`configureJsonSerialization`) in F#, `std.json` in Blood.
- Message evolution rules (documented for Works): add fields as optional, never rename or retype; readers ignore unknown fields (`std.json` does this unless `deny_unknown_fields` is set, so never set it on events). A breaking change gets a new type and topic (`PaymentConfirmed.v2`), and the producer publishes both until every consumer moves.
- Wire protocol: `HELLO` carries the protocol version and feature bits; the broker answers with the version it speaks or closes with `UnsupportedVersion`. Unknown frame types are a protocol error.
- Storage: every segment and state file has a magic and format version. A broker that reads a newer or unknown version refuses to start instead of guessing.

### 3.10 Simplicity and predictable operations

- Five concepts (section 2). If a feature needs a sixth, it waits for a real need.
- Every limit is explicit, has a default and appears in `arteria.toml` with a comment.
- Fail closed with a named error: `Full`, `TooLarge`, `Denied`, `Conflict`, `UnknownTopic`, `UnsupportedVersion`. No silent drops.
- Same input, same behavior: one thread, deterministic delivery order, and tests that run the whole broker against `std.sim.SimNet` and `std.sim.SimFs`.
- No auto-tuning or heuristics.

## 4. Wire protocol (summary)

Frame: `len u32 | kind u8 | corr u32 | payload`, big-endian. `corr` matches a reply to its request.

| Client -> broker | Broker -> client |
| --- | --- |
| `HELLO(version, features, name, token)` | `WELCOME(version, max_frame, max_inflight, heartbeat)` |
| `DECLARE_TOPIC(name, partitions, max_bytes, max_age)` | `OK` / `ERROR(code, text)` |
| `DECLARE_SUBSCRIPTION(name, topics, mode, retry)` | `OK` / `ERROR` |
| `PUBLISH([topic, key, id, headers, body])` | `CONFIRM([offset])` / `REJECT([code])` |
| `SUBSCRIBE(subscription, credit)`, `CREDIT(n)` | `DELIVER(tag, topic, partition, offset, attempt, id, key, headers, body)` |
| `ACK([tag])`, `NACK(tag, delay, dead, reason)`, `EXTEND(tag, ms)` | `OK` / `ERROR` |
| `PING` / `PONG`, `CLOSE(code)` | `PING` / `PONG`, `CLOSE(code)` |

The full byte layout goes in `docs/protocol.md` in phase 0, with golden byte tests shared by the broker, the Blood client, and the F# and C# clients.

## 5. Repository layout

```
arteria/
  workspace.blood
  AGENTS.md
  .kiro/skills/blood/            Blood skill (imported)
  docs/plan.md, docs/protocol.md
  wire/                          Blood package `arteria.wire`: frame codec shared by the broker and the Blood client
  broker/                        Blood package `arteria` (entry `arteria.main`)
    config.blood                 arteria.toml and token permissions
    topology.blood               topology.json: what clients declared
    core/                        the broker without sockets: types, open, declares, publish, consume, settle, inspect
    session.blood                one connection's protocol state, socket-free
    server.blood                 poll loop: accept, read, write, timers
    main.blood                   `arteria serve`, `arteria hash-token`, dispatch to `ctl`/`tui`
    store/                       segments, index, recovery, retention
    subs/                        delivery state machine: leases, retry heap, DLQ, partition assignment
    cluster/                     router (split in `cluster/router/`) and peer links
    admin.blood                  HTTP health, ready, metrics, API
    disk.blood                   free-space probe for the disk alarm
  ctl/                           Blood package `arteria.cli`: `arteria ctl` and shared admin HTTP client
  tui/                           Blood package `arteria.dashboard`: `arteria tui` terminal dashboard
  client/blood/                  Blood package `arteria.client`
  client/dotnet/
    Arteria.Client/              F# library (net10.0)
    Arteria.Client.Tests/
    Arteria.Wolverine/           optional F# Wolverine transport, see 6.5
    Arteria.Client.CSharp/       C# feature-parity client (net10.0)
    Arteria.Client.CSharp.Tests/
    Arteria.Wolverine.CSharp/    optional C# Wolverine transport
  testdata/frames/               golden frames for all clients
  Dockerfile, deploy/Containerfile, deploy/container.toml, deploy/arteria.toml
```

## 6. Phases

Each phase ends with `blood check`, `blood lint` and its tests passing (and `dotnet test` for .NET phases).

### 6.0 Foundations

- `workspace.blood` pinning toolchain `0.0.25`, `.gitignore` entries for `.blood/`.
- `docs/protocol.md` with the byte layout; `wire.blood` codec with golden byte tests in `testdata/frames/`.
- Poll-loop skeleton: accept, `HELLO`/`WELCOME`, `PING`/`PONG`, frame-size limit.
- Done when an F# console app and a Blood test both complete the handshake with a running broker.

Status: done. `wire/` encodes and decodes every frame kind in the protocol, checked against 18 golden frames in `testdata/frames/` by both the Blood and the F# tests. The broker authenticates `HELLO` against SHA-256 token digests, answers `PING`, refuses frames before `HELLO`, oversized frames and frames only the broker sends, closes a connection without `HELLO` after 5 s, pings an idle client after one heartbeat and closes it after three. The other frames answer `ERROR(Internal, "not implemented yet")`. The live handshake tests pass from Blood (`broker/live_tests.blood`) and F# (`Arteria.Client.Tests/LiveTests.fs`). Settings come from `ARTERIA_*` environment variables until `arteria.toml` in 6.3. Moved to 6.3: the poll loop runs on real sockets only; whole-broker tests on `std.sim.SimNet` come with the publish path.

### 6.1 Storage

- Segments, CRC, sparse index, roll, recovery by truncation, retention by acked offset and `max_age`, `max_bytes`.
- Tests: property tests over random append/crash sequences with `std.sim.SimFs` (`sim_fs_crash`), checking that every confirmed record survives and nothing after a torn write is read.
- Done when crash tests pass for `group` and `interval` sync over many seeds.

Status: done. `broker/store/` holds the partition log (`Log`) and the topic over its partitions (`Topic`). Crash tests on `std.sim.SimDisk` run 40 seeds each of random appends, syncs and power losses, with and without torn sectors and with segments rolling every few records: every synced record survives unchanged, nothing past a torn record is read, and appends continue from the survivors. Removing the `sync` or the directory sync on segment creation makes them fail. Other tests cover reopening, reads across segments and their limits, release and expiry, `Full`, `TooLarge`, a torn tail, corruption in a sealed segment, a foreign file, a partition count conflict, key-to-partition placement, and the real file system. The broker does not call the store yet (phase 3), so `blood lint` reports its public API as `unwired_export`. A quick probe on the development machine (btrfs on NVMe, release build) appended 20,000 1 KiB records with an fsync every 100 in 254 ms and read them back in 4 ms.

### 6.2 Delivery state

- Pure state machine per subscription: ready, in flight (lease), retrying (timer heap), acked floor plus sparse acked set, dead. `shared` and `ordered` modes, partition assignment.
- `state.log` and `state.snap` persistence and replay.
- Tests: model-check the state machine with `pkg/verify` (no message lost, no message delivered past `max_attempts`, at most one in flight per partition in `ordered` mode), plus crash tests on the state files.

Status: done. `broker/subs/sub.blood` is the per-subscription state machine (namespace `arteria.subs`): credit, leases, retries with backoff, dead letters handed to the broker and confirmed with `dead_written`, `shared` and `ordered` modes with partitions spread over consumers by id, retention, and restore after a restart. `broker/subs/state.blood` persists it as a journal plus snapshot named by topic and partition, so a subscription can gain or lose topics without losing state. File I/O on raw descriptors moved to `broker/fsio.blood`, shared with the store.

Checks:
- A property test (`verify.property`, 400 random runs with shrinking) drives consumers attaching, detaching, acking, nacking, lease expiry and publishing, audits every invariant after each step, then drains: no message is lost or finished twice, ordered deliveries always come at the partition's floor, no delivery exceeds `max_attempts`, and every message ends acked or dead-lettered. Planted bugs (ordered mode ignoring a waiting retry, no attempt limit, a detach that drops leases, a floor that moves one step) each make it fail.
- This is randomized evidence, not an exhaustive proof: `Spec.explore` needs hashable states and the real `Sub` holds maps and sets. An abstract model can be added if a bug ever slips past the property test.
- Crash tests on `std.sim.SimDisk` (40 seeds of random outcomes, syncs, checkpoints and power losses): after each crash every outcome synced before it is restored and nothing that never happened is. Skipping the journal fsync or the snapshot fsync before its rename makes them fail. A replay test shows that an old journal record left behind by a crash between the snapshot rename and the truncation does not reset a newer attempt count; replaying without the sequence check makes it fail.

### 6.3 Broker

- Publish with group commit and confirms, deduplication window, declare and topology merge, subscribe with credit, ack/nack/extend, heartbeats, auth and ACLs, all limits, graceful shutdown, `arteria.toml`.
- Tests: whole-broker scenarios on `SimNet` + `SimFs` (two consumers on one subscription each get a disjoint share and together get every message, while a second subscription gets all of them; slow consumer; consumer crash mid-batch; publisher retry after lost confirm; disk full).
- Done when `arteria serve` runs from the container and passes a live smoke test.

Status: done. `broker/core.blood` joins the store and the subscription state behind `Broker.handle` (one request) and `Broker.settle` (end of a poll batch); the server loop only moves bytes and calls them. Each batch: fsync the topics written, send the confirms, let subscriptions see the new records, deliver, write dead letters to `$dlq.<subscription>` (synced before the source offset is marked done), journal subscription changes (synced at most every 200 ms), and every 10 s delete segments every subscription is past or that are past `max_age`. Each subscription also gets a `$redrive.<subscription>` topic only it reads, for redrive in 6.6.

- Config: `arteria serve [CONFIG]` reads `arteria.toml` (default path, or `$ARTERIA_CONFIG`); `deploy/arteria.toml` lists every key with its default. The `ARTERIA_ADDR`/`PORT`/`TOKENS` variables from phase 0 are gone.
- Tokens: `[[token]]` with `publish` and `consume` glob lists and a `declare` flag for creating topics and subscriptions. Declares, publishes and subscribes outside them get `Denied`.
- Deduplication: message ids per topic for `dedup_window_ms` (10 min) and at most `dedup_max` (100,000), in a `SecureMap` with a random key. It is kept in memory and rebuilt at open from the ids of the newest `dedup_max` records of each partition stored within the window (`recall_ids`, `docs/performance-plan.md` 1.1), so a resend after a restart is still recognized.
- Backpressure: a connection with `max_inflight` unconfirmed messages is not read until its confirms go out.
- Shutdown: SIGTERM or SIGINT stops accepting connections and handing out deliveries, runs the loop until every publish is confirmed and every reply written (at most 5 s), sends `CLOSE(ShuttingDown)` and waits up to 1 s for it to go out, then syncs and closes every file (a failed sync is logged) and exits 0 (checked by hand).
- A broker failure that does not stop it (a journal write, a retention pass) is printed to stderr; structured logs come in 6.6.

Not done, moved to later phases:
- The free-disk watermark (done in performance phase 4: `[limits] disk_free_limit` with a POSIX `statvfs` probe).
- Whole-broker tests on `std.sim.SimNet`: `broker/core_tests.blood` drives `Broker` directly (10 scenarios: confirm then deliver then ack, fanout and competing consumers, deduplication, permissions, declare conflicts and bad names, retry then dead letter, `corr` 0 publishes, disconnect and redelivery, restart, configured topology), and the live tests cover the socket loop.

Measured on the development machine (release build, btrfs on NVMe, one client on loopback, 1 KiB messages): publishing one message per `PUBLISH` with two in flight confirms about 1,000 messages/s, because each batch waits for its own fsync; batches of 100 confirm 20,000 messages in 261 ms (about 76,000/s). Many publishers share one fsync per poll batch, so the single-message rate grows with concurrency; the F# client should batch (6.5).

Added after phase 6: the files a batch wrote are fsynced at the same time on pool threads (`arteria.fsio.sync_all`), since concurrent `fdatasync` calls share one journal commit and device flush (on btrfs on NVMe: 2 files 2.1 ms in turn, 1.1 ms at once; 8 files 8.3 ms and 1.4 ms). The subscription journals sync the same way. The loop still waits for the flush. The `interval` sync policy came too: `sync = "interval"` confirms and delivers on write, then fsyncs the written topics every `sync_interval_ms` (default 100) after the replies are out. A machine crash can lose what was confirmed in the last interval and cut a log that consumers had already acked; on restart, subscription state at or past the new end of a log is dropped, so the records that take those offsets again are delivered (`Sub.restore`, crash test in `core_tests.blood`). The policy is per broker, not per topic yet. Benchmark: `bench/README.md`.

### 6.4 Blood client and `works.events`

- Before this phase: bump `works/blood/workspace.blood` to toolchain `0.0.25` and fix what breaks (decision 3).
- `arteria.client`: connection, publish with confirms and local in-flight window, consumer loop with credit, ack/nack, reconnect with backoff.
- In `works/blood/core/events`: add a `works.events.Arteria(cfg)` layer for the existing `Bus` service and an Arteria-backed `listen`. Slice code keeps calling `works.events.publish`; only the app's `provide` changes.
- Done when the `live:` event round-trip tests in `works/blood` pass against Arteria (env var `WORKS_ARTERIA_TEST`).

Status: started. `client/blood` is the `arteria.client` package: `Conn` (handshake, request/reply correlation, heartbeats, timed delivery wait with buffered deliveries, and pipelined `PUBLISH` batches bounded by `max_inflight`) and a linear `Client` (replayed declares and consumers, single and explicit-batch confirmed publishes, subscribe/credit/ack/nack/extend, reconnect with exponential backoff across `Config.nodes`). Unit tests cover address parsing; 8 live tests pass against a running broker (declare/publish/consume/ack, split/pipelined batch publish, nack retry, refused token, node-list failover, `corr = 0` error capture, fanout to two subscriptions, credit bounding unacked deliveries). Remaining: collecting concurrent `publish` calls into shared frames, the `works.events.Arteria` layer and the `works/blood` integration (the client needs a `.Git` package source for the separate works workspace).

### 6.5 F#/C# clients and Works integration

- `Arteria.Client` / `Arteria.Client.CSharp`: `Connection` (reconnect, heartbeats, TLS-ready), `Publisher` (`PublishAsync` returns after `CONFIRM`), `Consumer` (handler per message, ack on success, nack on exception, `IHostedService` helper), batch fetch helper.
- `Arteria.Wolverine` / `Arteria.Wolverine.CSharp`: feature-matched Wolverine 6.63 transports.
  - `UseArteria(fun o -> ...)` with conventional routing: each cross-app message type maps to a topic named after the type, and each app gets one subscription bound to the types it handles, named from the Wolverine `ServiceName` and shared by all its instances (replaces `UseRabbitMq` + `UseConventionalRouting` + `AutoProvision`).
  - Sending endpoints publish inline and wait for `CONFIRM`, so `BrokerOutbox` failure policy (inline send, `SendRawMessageAsync` replay, `x-outbox-replay` header) keeps working unchanged. The Wolverine envelope id becomes the Arteria message id, so outbox replays are deduplicated.
  - Listening endpoints map handler success to `ACK`, failure to `NACK` (Arteria's retry policy owns retries and dead-lettering), and Wolverine's own retry rules to `NACK(delay)` when a handler configures them.
  - Envelope headers travel as Arteria headers. The body is the bytes from `configureJsonSerialization`, with `type` set to the message type name, so the Blood app can decode it with `works.events.decode`.
  - Spike first: a transport with one sender and one listener in a console host, to confirm the 6.63 transport API (`BrokerTransport<TEndpoint>`, `ISender`, `IListener`) covers inline sends with confirms and manual ack. `EnableWolverineControlQueues` is dropped: it is RabbitMQ-specific and Works does not rely on it.
- Done when the `BrokerOutbox` outage test (60 messages, broker killed and restarted) passes on Arteria with all messages delivered once, a run with two `Works.App` instances handles each message on exactly one of them, and Works plus Accounting run without `some-rabbit`.

Status: done.

- `Arteria.Client` (`Client.fs`): `ArteriaClient` reconnects with backoff, replays declares and consumers on every new connection, batches concurrent publishes into one `PUBLISH` within the broker's `max_inflight`, and fails a publish at once while disconnected so an outbox can keep the message. `SubscribeAsync` acks on success, retries on an exception and dead-letters on `DeadLetter`. Corr-0 broker errors (an ack of a tag a lost connection held) go to the log instead of closing the connection.
- `Arteria.Wolverine`: `UseArteria` adds the transport and a routing convention. Types without a local handler go to the topic named after their message type name; handled types bind to one subscription per app, named after `ServiceName` and shared by its instances. The subscription endpoint is inline, so acks follow the handler and failures reach `ISupportDeadLetterQueue`; with `RetryInBroker` (default) they go back to the broker for its retry policy.
- Spike answers: Wolverine 6.63's `TransportBase`/`Endpoint`/`ISender`/`IListener` cover inline sends with confirms and manual acks; the SharedMemory transport was the template. In buffered mode Wolverine settles failures through its own dead letter storage, which is why the endpoint is inline.
- Tests against a running broker: 5 client tests (handshake, refused token, 500 concurrent publishes delivered exactly once, a failing handler retried, an unknown topic refused) and 2 Wolverine tests with in-process hosts (two instances of the handling app split 40 events with none lost or duplicated; a handler failure is retried by the broker and succeeds). A manual run restarted the broker under a connected client: it reconnected, resubscribed and received a message published after the restart.

Works integration (works commit "Switch integration events from RabbitMQ to Arteria"):
- Both `configureEventBus` functions call `UseArteria` with subscriptions `works-app` and `works-accounting`; `requireRabbit` and `WolverineFx.RabbitMQ` are gone. The projects reference `$(ArteriaDir)/client/dotnet/Arteria.Wolverine` (`Directory.Build.props`, default `../arteria`). The dev broker runs in the `some-arteria` container with `arteria.dev.toml`; `Works.Runner` starts it instead of `some-rabbit`.
- Two transport fixes found on the way: topic endpoints are inline (buffered sends retried in memory and never reached `BrokerOutbox`), and the routing convention adds a conventional subscription to each sender endpoint, as Wolverine's own conventions do, because `AllSenders` policies (the outbox's) skip endpoints without one.
- Cross-app flow: with `AccessSync:PublishOnStartup`, Works.App published 3 `UserAccessChangedEvent` and 15 `ApprovalTypeChangedEvent`; Accounting handled all 18 once.
- Outage test: the broker stopped right after Works.App started and before it published; 18 rows went to `integration_outbox`; after the broker came back the drainer sent them, the table emptied, and Accounting handled 18, none twice.
- Two `Works.App` instances shared `works-app` (2 consumers); 20 `UserAccessTouched` events published to its topic were each delivered once (20 deliveries, 20 resulting `UserAccessChangedEvent`). The split between the instances is not visible in the Works logs; `Arteria.Wolverine.Tests` checks the split.
- Not done: the `some-rabbit` container is left in place (stopped); Works CI does not check out Arteria (set `-p:ArteriaDir=...` or check it out next to works), and the E2E tests need a broker on `127.0.0.1:5680` as they needed RabbitMQ before.

### 6.6 Operability and release

- Admin HTTP, metrics, `ctl` (lag, peek, DLQ redrive and purge, snapshot), structured logs, `Dockerfile`, `deploy/Containerfile`, example `arteria.toml`, README.
- Benchmarks for the targets in 3.8, kept as `blood bench` cases.
- Done when Works runs a week on Arteria in development with no lost or stuck message, and `ctl` answers "what is stuck and why" without reading logs.

Status: done except benchmarks (written separately, `bench/`).

- Logs: logfmt on stderr (`broker/log.blood`) for connections, refused clients, declares, dead letters, expiry, retention and state failures, snapshots and refused admin requests.
- Admin HTTP on `admin_listen` (default `127.0.0.1:5681`, empty turns it off), served by the same poll loop: `/health`, `/ready`, `/metrics` open; `/api/topics`, `/api/subscriptions`, `/api/clients`, `/api/logs`, `/api/peek`, `POST /api/redrive`, `/api/purge`, `/api/snapshot` need a token with `admin = true`. It is a small GET/POST-only HTTP/1.1 handler with query parameters and no bodies, not `pkg/http`, so the broker keeps one thread and one loop. `/ready` is ready once recovery finishes and listens; it answers 503 while the disk-free alarm (`[limits] disk_free_limit`) is active (added in performance phase 4). The broker keeps a bounded in-memory ring of recent logfmt entries for `/api/logs` (2,000 lines, trimmed to half when full) and tracks open sessions for `/api/clients` (`greeting`, `ready`, `closing`, plus attached subscriptions).
- Metrics: connections; per topic messages, bytes, published and expired; per subscription lag, in flight, retrying, consumers, delivered, dead-lettered and pending dead letters.
- Dead letters: each subscription keeps a dead letter floor in `subs/<name>/dlq.floor`. Redrive copies pending dead letters (or one offset) to `$redrive.<name>`, which only that subscription reads, without the `x-` headers and with `x-original-topic` and `x-redriven-at`; purge moves the floor; retention deletes `$dlq` segments below it.
- Snapshot: syncs every topic and journal, then copies `data_dir` to `backup_dir/arteria-<ms>` with each file fsynced. The loop does nothing else meanwhile, so the copy is consistent; a copy opens as a broker data directory.
- `arteria ctl` (`ctl/ctl.blood`, package `arteria.cli`): status table, topics, subscriptions, clients, logs, peek, dlq, redrive, purge, snapshot.
- `arteria tui` (`tui/run.blood`, package `arteria.dashboard`): full-screen terminal dashboard over the admin HTTP API, client-side like `ctl`, so it runs over SSH or against a published container admin port. Overview with published/delivered messages/s graphs, Topics and Queues tables with per-row sparklines and selected detail charts, Connected clients, Logs, and a virtual command line running `ctl` commands. It samples the admin API once per second, keeps 90 seconds of rate history, and renders headless-testable panels in `broker/tui_tests.blood`; key bindings, views, API fields and container usage are documented in `docs/admin.md`.
- Container: root `Dockerfile` builds the binary from source in an openSUSE Tumbleweed build stage and copies it into a minimal runtime stage (the binary needs glibc 2.42 for `cfgetispeed`); `deploy/Containerfile` keeps the local host-built flow (`blood build arteria.main -o deploy/arteria` first). Both run as a system user with `/data` as a volume and stop on SIGTERM; `deploy/container.toml` has no tokens and `ARTERIA_*` environment overrides configure it. Built and run once: health answered and the broker stopped cleanly with `podman stop`.
- Tests: `broker/admin_tests.blood` (request parsing, open and protected routes, clients/logs endpoints and filters, peek/redrive/purge with the floor surviving a restart, snapshot that reopens as a broker, logfmt, ctl argument mapping) and `broker/tui_tests.blood` (arguments, rate sampling, console parsing, rendered views and graphs). Checked by hand against a running broker: `curl /metrics`, every `ctl` command, a refused token, and `arteria tui` driven in a pty (all tabs, console command execution, clean exit).

### Not in v1

Replication or failover (draft plan for after v1: `docs/cluster.md`), native TLS (until `pkg/tls` is fit for production), scheduled or delayed publish, per-key concurrency inside `ordered` partitions, header-based filters, priorities, a web UI.

## 7. Risks

- **Blood is pre-alpha with no back-compat.** Toolchain upgrades can break the broker. Pin the toolchain and upgrade on purpose. Arteria's own disk and wire formats are versioned independently of Blood.
- **Single-threaded loop.** Fine for Works' request-driven volume. Topic fsyncs, subscription journal syncs, dead-letter syncs and retention directory syncs run on the flush thread (`broker/flusher.blood`); segment roll, state checkpoint and snapshot fsyncs still run on the loop.
- **Wolverine internals.** The transport depends on Wolverine 6.x transport APIs, which can change between minor versions. Pin Wolverine and run the transport tests on every Wolverine upgrade.
- **Single node.** A dead disk loses unconsumed messages since the last backup. Accepted for v1; the outbox only covers broker downtime, not data loss on the broker.

## 8. Decisions

Decided 2026-12-25:

1. **Languages:** the broker is written in Blood. Clients exist for Blood (`arteria.client`), F# (`Arteria.Client` + `Arteria.Wolverine`) and C# (`Arteria.Client.CSharp` + `Arteria.Wolverine.CSharp`).
2. **Wolverine:** option A, a Wolverine transport (`Arteria.Wolverine`). The 6.5 spike checks that the transport API in Wolverine 6.63 supports it; it no longer chooses between A and B.
3. **Toolchain:** Blood `0.0.25` for Arteria. `works/blood` moves from `0.0.19` to `0.0.25` before phase 6.4, as its own change, with its tests, `blood check` and `blood lint` passing.
4. **Single node** for v1.
5. **No native TLS** in v1. Listen on localhost or a private network; use WireGuard or a TLS terminator for traffic across hosts.
