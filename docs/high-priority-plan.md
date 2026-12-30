# Arteria high-priority analysis and plan

## Status after review (2026-12-27)

Every item below was checked against the code. **Fixed** items have a test that fails without the fix (checked by planting the old code back) unless noted; **deferred** items are valid but are design work beyond a bug fix; **not a bug** items are explained.

| Item | Verdict | What changed |
| --- | --- | --- |
| 4 P0 group-commit fsync failure | Fixed | `commit` refuses only messages of topics whose fsync failed (`Internal` in their `Outcome`), keeps other outcomes, rolls the failed partitions back to their last good fsync (`Log.rollback`, so a retried fsync cannot pass off pages the kernel dropped), forgets their dedup ids so a resend stores them, and subscriptions under `group` only see records up to `Log.synced_next`. Test: `failure_tests.blood`, an `EIO` on each of 159 disk operations around one publish, then a power loss. |
| 4 P0 journal append / checkpoint failure | Fixed | Changes whose journal write failed go back to the subscription (`Sub.untake_changes`) for the next batch; a checkpoint whose journal sync fails after the truncate no longer leaves a hole. Tests: `failure_tests.blood` (journal), `state_tests.blood` (checkpoint). Not done: an unhealthy or write-refusing state after repeated I/O errors. |
| 4 P0 duplicate topics in a subscription | Fixed | `SubSpec.of` and `Topology.load` keep each topic once. Test in `failure_tests.blood`. |
| 4 P0 backlog / drain | Partly valid, fixed | Frames left in a session's inbox at `max_inflight` waited for another socket event when their confirms came later, as in a cluster; releasing confirms now re-arms the drain. The busy-spin claim does not hold: the 0 timeout lasts one turn. Checked with the live tests; no unit test, since the socket loop has none. |
| 4 P0 unbounded memory | Partly fixed | `/api/peek` stops after 4 MiB of bodies; consumer credit is capped by the new `max_credit` (default 1024, in `[limits]`), which bounds the leases and delivery frames one consumer holds. Deferred: byte limits on session and peer link outboxes, and recovery that reads each segment file whole (one at a time, at most `segment_bytes`). |
| 4 P1 `bury` duplicates on sync failure | Fixed | A failed dead letter sync rolls back what that round appended. Covered by the fault sweep in `failure_tests.blood`. |
| 4 P1 redrive partial failure | Fixed | A redrive that stops early syncs what it copied and moves the floor past it; a failed sync drops the copies. Left: if only the floor write fails after the copies are synced, a retry copies them again. Test: fault sweep in `failure_tests.blood`. |
| 4 P1 declare not rolled back | Fixed, plus a related bug | A declare whose `topology.json` cannot be written is undone in memory. The fault sweep also found that a topic whose creation failed halfway left its first partitions on disk, so every retry got `Conflict`; `Topic.open` now removes a new topic it could not finish. |
| 4 P1 graceful shutdown | Fixed | Stop accepting and delivering, run the loop until confirms and replies are out (at most 5 s), flush `CLOSE(ShuttingDown)` for up to 1 s, then `Broker.sync_all` with failures logged. Checked by hand with SIGTERM after the live tests. |
| 4 P1 wall clock | Partly fixed | `Session.tick` clamps its differences. Deferred: monotonic time for leases and retries, since retry due times are stored in the journal as wall time and need a split between stored and in-process clocks. |
| 4 P1 slowloris / admin timeouts | Fixed | A frame must complete within 30 s of its first byte (`FRAME_TIMEOUT_MS`), and an admin connection is closed after 10 s. Test in `session_tests.blood` for the frame timeout. |
| 4 P1 peer timeout on every request | Not a bug | A link is one ordered TCP stream, so any reply late past `forward_timeout_ms` means the peer stalled (`docs/cluster.md` 3.5). Fewer stalls need the off-loop I/O below. |
| 4 P1 `Sub.done` growth | Deferred | Valid, but bounded: `max_attempts` is never unlimited, so a stuck offset dead-letters eventually. |
| 1 P0 settle scans, single-record reads, per-record writes | Deferred | Valid; dirty sets, timer heaps, a tail cache and batched writes are a redesign of the hot path, best done with a profile. |
| 1 P0 token clone | Not changed | Valid but small: one clone per request frame, not per message. |
| 1 P0 router clones and scans | Partly fixed | Placement is cached per topic and partition; an ack rebalances each consumer once instead of once per tag. Deferred: fewer message copies, deadline heaps in `tick`. |
| 1 P1 snapshot copy | Partly fixed | `copy_tree` lists each directory once. Deferred: streaming and running it off the loop. |
| 1 P1 blocking fsyncs on the loop | Deferred | Valid; moving roll, bury, journal and snapshot fsyncs off the loop is the architecture change in 3.1. |
| 1 P1 poll re-registration | Fixed | `flush` calls the poller only when the interest changes. Deferred: per-frame map churn in `to_sessions`. |
| 1 P1 `retain` scans, other notes | Deferred | Valid and small (every 10 s); peek is capped (above). |
| 2 Build speed | Deferred | Valid suggestions (split the TUI and `ctl` out of the broker package, split large files); they are restructuring, not fixes. The router crash tests run 2 sync policies x 8 seeds, not 3 x 7. |
| 3 Architecture | Deferred | Design notes; the credit cap covers part of 3.2. |

Analyzed the current working tree as-is, including the uncommitted cluster phase-5 / benchmark changes. `blood check` passes.

## Current structure

- **`wire/`**: codec and wire types shared by broker/tests.
- **`broker/core.blood`**: socket-free broker state machine (`handle`/`settle`), publish/dedup, declarations, consumers, journals, retention, admin model.
- **`broker/server.blood`**: one-thread poll loop, sockets, timers, admin HTTP, peer links.
- **`broker/store/`**: segmented partition logs (`log.blood`), record encoding (`record.blood`), topics (`topic.blood`).
- **`broker/subs/`**: delivery state machine (`sub.blood`), policies (`policy.blood`), durable journal/snapshot (`state.blood`).
- **`broker/cluster/`**: socket-free router (`router.blood`) with rendezvous placement, forwarding, credit split, topology merge; peer link protocol (`link.blood`).
- **`broker/admin|manage|ctl|tui.blood`**: admin API, metrics, peek/redrive/purge/snapshot, CLI dashboard.
- **Clients**: Blood client (`client/blood`) plus feature-matched F# and C# clients and Wolverine transports under `client/dotnet`.

Strengths: clean separation between sockets, protocol, broker core, storage and delivery state; deterministic simulation tests; good crash-test coverage in storage/state; explicit wire/storage format versions.

The biggest issues are that the **event loop does global scans on every wakeup**, the **delivery and cluster paths allocate/clone heavily**, several **unbounded buffers/credits can exhaust memory**, and a few **failure paths violate durability or liveness assumptions**.

---

## 1. Performance optimization — high priority

### P0: `settle` does O(all state) work on every poll wakeup

`Server.settle` runs after every `Poll.wait` iteration (`server.blood:504-541`). It loops every connection, removes/reinserts each session from a `Map`, calls `client_status` (another broker `clients` remove/insert), and flushes (`server.blood:366-380`). `Broker.settle` then loops every subscription and stream on every wakeup:

- set ends via string map lookup: `core.blood:909-914`
- tick/pump/deliver every subscription: `core.blood:725-750`
- `report_blocked` scans all peer consumers: `core.blood:754-763`
- `bury` and `journal` scan all subscriptions: `core.blood:777-854`

`Sub.pump` even calls `promote` for all streams **before** checking whether there are consumers (`sub.blood:463-470`), and `promote` scans the entire `waiting` map and allocates/sorts a due vector every time (`sub.blood:363-373`). `Sub.tick` similarly scans all leases every time (`sub.blood:327-338`).

With thousands of streams/consumers/connections this is paid both while idle (20×/s due to the 50ms tick) and under load (once per poll batch). Fix with dirty sets, only touching subscriptions/topics changed since the last settle, and **min-heaps / timer wheels** for lease deadlines and retry deadlines instead of map scans. Also avoid per-connection `Map` remove/insert churn (`server.blood:301-313`, `366-378`).

### P0: delivery reads one record per call with a 64 KiB allocation and pread

For every delivered message, `delivery()` does a string topic lookup and calls `Topic.read_from(..., 1, 0)` (`core.blood:703-722`). `Log.read_from` allocates a fresh 64 KiB `Bytes` buffer, binary-searches marks, calls `pread`, scans/CRC-validates the record and decodes/copies it (`log.blood:341-388`). `bury` uses the same single-record read path (`core.blood:785`). The plan's bounded in-memory tail cache is not implemented.

This is likely the largest per-message CPU/allocator cost after the event-loop scans. Add a bounded tail cache of parsed records, batch contiguous offsets per partition, and avoid the per-delivery `Assign.topic` string clone + `topic_index` lookup (`sub.blood:37-45`, `core.blood:704`).

### P0: `Token` is cloned on every request

`Broker.handle` calls `token_of`, which returns `b.cfg.tokens.get_cloned(index)` (`core.blood:376-378`, `592`). `Router.handle` does `r.cfg.tokens.get_cloned(token)` (`router.blood:725`). `Token` contains `name`, a `Vec<u8>` digest, and `publish`/`consume` `Vec<str>`, so every PUBLISH/ACK/NACK/CREDIT clones all of that. Return a borrowed view/index or pass the token index through the path instead.

### P0: one `write` syscall per record

`Log.append` encodes one record into `scratch` and calls `write_all_at` (`log.blood:269-296`); `on_publish` calls append per message (`core.blood:452-479`). Batch-encode all messages for a partition in a settle batch and issue one pwrite per partition (still handling segment roll boundaries), and keep one dirty write path. Related per-message allocations: `dedup_key` builds a new string per publish (`core.blood:423-425`), and `dedup_order` compacts by copying the live prefix (`core.blood:428-445`); use an id/topic-index key or a ring buffer.

### P0: cluster router clones messages repeatedly and recomputes placement per message

- `route()` calls `placement()` per published message (`router.blood:305-316`), which allocates a score vector, builds `"node\ntopic\npartition"` strings, hashes, and sorts for every node (`router.blood:26-39`). Cache placement per `(topic, partition, membership)` and invalidate on link/membership changes.
- A publish is cloned into `PubJob.messages` (`368-386`), then cloned again in `dispatch` (`339`), then cloned again in `send_part` (`323-332`). `PeerDeliver` is cloned on receipt (`833-835`). Use indices/shared buffers/move instead of repeated deep copies.
- `on_ack` does `release_held` + `rotate` + `rebalance` **per tag** (`633-673`), each removing and reinserting the consumer map entry and rescanning windows; batch the accounting and rebalance once after the tag loop.
- `Router.tick` scans all in-flight calls, all tags and all consumers every settle (`915-948`); `expire_oldest` scans all tags per delivery (`706-716`). Use deadline heaps/per-consumer tag indexes. This shows up already in the benchmark as roughly 2× CPU for a 3-node cluster.

### P1: snapshot copy is quadratic in directory size and blocks the loop

`copy_tree` re-lists the source directory on every loop iteration (`manage.blood:315-342`), reads each whole file into memory, and fsyncs files sequentially. `Broker.snapshot` runs it on the poll loop and `sync_all` fsyncs all topics/journals sequentially first (`manage.blood:346-375`). Move `Fs.list` outside the loop, stream files in chunks, parallelize fsyncs, and keep long snapshot work off the event loop or chunked.

### P1: blocking fsyncs on the poll thread

Besides snapshot, segment `roll()` performs a sync of the old segment plus header sync/dir sync on the loop (`log.blood:260-266`); `bury` calls `topics[dlq].sync()` per subscription each settle (`core.blood:777-811`); `journal` waits on `sync_all` (`core.blood:816-854`); group commit waits on fsync (`core.blood:675-701`). Any slow device flush stalls all sockets, timers and peer heartbeats. Move roll/bury/journal/snapshot fsyncs to pool threads or an I/O thread and feed completions back to the loop, while preserving group commit.

### P1: poll re-registration and per-Out session churn

`flush` calls `watch` on every flush (`server.blood:111-125`), even when interest did not change, causing an `epoll_ctl`/`kevent` modify per read event. `to_sessions` removes/reinserts the session for every outgoing frame (`server.blood:301-313`); a batch of replies to one client does many map operations. Track interest in the session and coalesce outputs per connection.

### P1: `retain` scans all topics × partitions × subscriptions × streams every 10s

`core.blood:864-903` does `stream_of` string comparisons per partition per subscription and a second pass over all streams to update starts. Index streams by `(topic, partition)` and make retention incremental rather than a single blocking pass.

Other worth noting:

- `admin /api/peek` allows `count` up to 1000 records of arbitrary message size and builds the whole JSON in memory (`manage.blood:224-239`, `admin.blood:146-152`). Cap total response bytes or stream responses.
- `Session.receive` allows a single PUBLISH frame with many messages to exceed `max_inflight` by tens of thousands of messages (`session.blood:142`, `server.blood:202`).
- `on_publish` and `serve` log synchronously to stderr (`server.blood:315-321`); a slow log consumer can block the loop.

---

## 2. Build speed — high priority

1. **The TUI stack is compiled into the broker package unconditionally.** `broker/package.blood` depends on `tui`, `terminal`, and `ui.tokens`; `main.blood` imports the TUI command (`main.blood:67-69`). That pulls in `fuzzy`, `ansi`, `ui.doc`, and terminal FFI for every broker check/build, even though `serve` never needs them. Split TUI (and probably `ctl`) into separate packages/binary entry points so `arteria serve` does not typecheck/build the 1,398-line TUI and its dependency tree. This also shrinks the server binary and attack surface.
2. **Large monolithic files hurt incremental checking.** `core.blood` is ~999 lines, `router.blood` ~979, `tui.blood` ~1398, `server.blood` ~660. Splitting by concern (router placement/credit/publish/topology; core publish/deliver/journal/retain; TUI screens/widgets) reduces recheck scope and makes edits less likely to invalidate large files.
3. **Default test suite is heavy.** `blood test path/file_tests.blood` is fast when targeted, but whole-package tests include:
   - `verify.property` with 400 trials (`sub_property_tests.blood:171`)
   - router random simulation 12 seeds × 120 steps plus crash matrices over 3 sync policies and 7 seeds each (`router_tests.blood:513`, `745-768`)
   - store crash tests 3 × 41 seeds (`log_tests.blood:256-278`) and state 40 seeds

   Keep fast seeds in the default path and move exhaustive property/fuzz/crash matrices behind an explicit flag/CI target or environment variable; avoid `PoolTasks` in tests that can use deterministic tasks where possible.
4. Keep `wire` separate as it already is; consider splitting the broker into packages matching `store`, `subs`, `cluster` (currently direct subdirectories of one package) so unrelated changes do not invalidate the whole broker package during development.
5. Fresh-checkout / dependency resolution is not the issue; cached `blood check` is effectively instant. The real cost is full build/check of the monolithic package, TUI dependencies, and test runtime.

---

## 3. Node architecture — high priority

1. **Single-threaded event loop is now coupled to synchronous disk I/O and admin work.** The design target (“one loop, no locks”) is good, but fsync/roll/bury/snapshot/stderr/logging must not block the loop. Cluster peer heartbeat is 3 × 1s by default, so a multi-second disk stall can close healthy peer links; client heartbeats and graceful shutdown are similarly affected. Offload blocking I/O to worker threads with completion events; keep protocol state deterministic on the loop.
2. **No byte-level backpressure for deliveries and links.**
   - Consumer credit is an unbounded `u32` (`SUBSCRIBE`/`CREDIT`), and `Sub.pump` leases/sends everything credit allows in one settle; `Session.outbox` is an unbounded `Bytes` (`session.blood:29-34`). A slow consumer with large credit can accumulate huge numbers of leases and unsent encoded frames in memory.
   - Peer link outboxes are likewise unbounded in bytes, while `peer_max_inflight` counts messages; 8,192 × up-to-1 MiB messages is an enormous potential queue.
   - There is no `max_outbox_bytes` / `max_delivery_credit` / per-connection memory cap. Add high/low-water marks, pause pumping when outbox is above a threshold, cap effective credit, and count serialized bytes against limits. This is both a performance and an availability/OOM issue.
3. **Cluster router duplicates broker protocol semantics.** `Router` reimplements token checks, publish outcome handling, declare forwarding/merging, ACK/NACK/extend, and routes local traffic through a wire-like `SELF_CONN` self-link. It already duplicates validation and outcome logic from `core.blood`, creating divergence risk and extra encode/decode/clone cost. Refactor toward a typed internal request/route boundary: keep the socket-free router, but let local-node operations call the broker directly with typed messages and reserve wire encoding for remote peer links.
4. **Cluster scaling costs scale with consumers × nodes.** Every client consumer creates a peer consumer on every live node (`router.blood:585-601`, `link_up` re-subscribes all consumers at `862-864`), and `report_blocked`/`tick` scan all consumers/tags. With many nodes/clients this creates memory, reconnect storms and credit-split cost even for nodes holding no data for that subscription. The docs already flag skipping idle nodes; instrument and implement that before scaling node count.
5. **Placement/failover is stateless and deterministic (good), but topology conflicts are manual and can leave nodes inconsistent.** A cluster declare is broadcast to live nodes and returns on the first conflict (`router.blood:445-455`); other nodes may already have applied it, and conflicts are only logged/counted for manual repair. That is acceptable as a documented v1 tradeoff, but it should be visible in operational runbooks and tested when nodes heal with different definitions.
6. **Admin API shares the loop with broker traffic.** `/metrics`, `/api/logs`, `/api/peek`, snapshot copy and JSON encoding run on the poll thread. Large admin queries or a slow admin client can stall publishes/consumers. Cap response size and consider a separate bounded worker/thread for expensive admin operations.

---

## 4. Possible failures — high priority

### P0: group-commit fsync failure breaks durability and error attribution

`sync_dirty()` returns the set of failed topics (`core.blood:660-670`), but `commit()` collapses it to a single `failed` bool (`core.blood:675-701`):

- every pending publish in the batch gets `ERROR(Internal, "fsync failed")`, including messages on healthy topics and messages that were already refused (`Denied`/`Full`/`TooLarge`) with their real outcome replaced;
- `b.dirty.clear()` discards failed topics, so under `group` sync those records may never be fsynced again unless another write dirties the topic;
- `settle` continues to set stream ends and deliver records from the failed topic (`core.blood:907-920`), violating the documented invariant that a consumer never sees a message a crash could still lose.

Fix this before relying on `sync = "group"`: track failure per topic/partition, keep dirty state, fail/stop affected topics, only return errors for affected outcomes, and do not deliver unconfirmed/unfsynced records. Add a simulated fsync-error test for this path.

### P0: state journal append and checkpoint failures can silently lose delivery state

`journal()` calls `take_changes()` before `State.append`; if append fails, the changes are discarded and only an event is logged (`core.blood:816-854`). More seriously, if `State.checkpoint` truncates the journal and then the follow-up fsync fails, `st.size` is not updated (`state.blood:368-406`), so the next append writes at the old offset leaving a zero hole; replay stops at the first zero/torn record and loses subsequent state. Repeated disk errors cause per-batch logging and retry churn. Keep changes until append succeeds, make checkpoint transition recoverable across failures, and have the broker enter a healthy/unhealthy or write-refusing state on persistent state I/O errors.

### P0: duplicate topic names in a subscription create duplicate streams and state corruption

`SubSpec.of` sorts topics but does not deduplicate (`topology.blood:58-63`), and `open_sub` builds one stream per `(topic, partition)` entry (`core.blood:237-249`). Declaring or configuring a subscription with `topics = ["T", "T"]` produces two identical streams that both deliver every message and share the same durable stream key; on restore, only the first stream is reconstructed and the second starts from offset zero. Reject duplicate topics in declaration/config validation (or dedupe in `SubSpec.of`) and add a test.

### P0: `backlog`/flow-control state can leave frames stuck or busy-spin

`Session.receive` stops decoding once `unconfirmed >= max_inflight` and leaves remaining frames in `s.inbox` (`session.blood:151-183`). `take_requests` sets `backlog` only when that happens (`server.blood:192`), while `drain_backlog` clears the flag before processing (`server.blood:490-501`). In a cluster, confirms arrive later via the router; by then `backlog` may already be false, and `to_sessions` releasing `unconfirmed` does not re-arm draining. Remaining frames can sit in `s.inbox` indefinitely until another socket event. While `backlog` is true, the loop also runs with a 0 timeout and may busy-spin waiting for remote confirms. Re-arm draining when unconfirmed counts drop, and don't use a 0-timeout busy loop as the signal.

### P0: unbounded `peek`/outbox/link memory can crash the broker

Already described in architecture:

- `GET /api/peek` up to 1000 records can materialize hundreds of MB or more of decoded records + JSON;
- consumer credit/outbox and peer link outboxes have no byte cap;
- `Broker.open` recovery reads entire segment files (`log.blood:134-185`) — up to `segment_bytes` (default 64 MiB) per segment — into memory and CRC-scans all segments sequentially, risking slow startup and high peak memory on large retained data, missing the “< 2 s for 1 GiB / < 30 MiB idle” targets.

### P1: `bury` can duplicate dead letters forever on sync failure

`bury` appends each dead letter to `$dlq`; if the DLQ sync fails, it calls `restore_dead` and retries next settle (`core.blood:777-811`). The already-appended records remain in the DLQ log, so persistent sync failure grows the DLQ with duplicate copies while retrying every batch. Apply same failure/backoff logic as topic writes; avoid re-appending on sync failure or use a durable write-ahead marker.

### P1: redrive partial failure duplicates partly copied dead letters

`Broker.redrive` appends to `$redrive` and only moves `dlq.floor` after all copies and sync succeed (`manage.blood:260-294`). If it fails midway (e.g. target `Full`), already appended redrive records remain and a retry copies them again. This is at-least-once for redrive, but should be documented/tested or made idempotent with the redrive offset/floor.

### P1: declaration persistence is not rolled back on `topology.save` failure

`on_declare_topic`/`on_declare_subscription` open the topic/subscription and mutate in-memory topology before saving `topology.json` (`core.blood:382-419`). If save fails, the broker returns Internal but the in-memory state already contains the topic/sub; a retry then sees the existing in-memory definition and accepts without ever saving it. A restart loses the declaration while files remain on disk. Save first or roll back in-memory state on failure.

### P1: graceful shutdown does not drain clients/links

`serve` calls `settle` once then `close_all` (`server.blood:545-562`), which queues `CLOSE(ShuttingDown)`, calls nonblocking `flush` once and immediately closes every fd. It does not wait for pending confirms/outbox to drain, and `Broker.close` ignores sync errors (`core.blood:347-360`). Under SIGTERM with a full socket buffer or slow client, the Close/confirm may be lost; clients see a disconnect instead of `ShuttingDown`. In a cluster, pending router/link work is also not drained. Implement the documented bounded wait for confirm/outbox flush and report sync failures.

### P1: wall-clock timers and unclamped session time differences

`server.now_ms()` uses `std.time.wall_ns()` (`server.blood:127-130`) for leases, retries, sync intervals, forward timeouts and dedup windows; an NTP/wall step backward or forward can delay/advance all leases and retries at once. `Session.tick` subtracts `now_ns - opened_ns`/`heard_ns` without the `std.num.min` clamp used elsewhere (`session.blood:187-203`). Use monotonic time for in-process elapsed intervals/timeouts and keep wall time for persisted/display timestamps; at minimum clamp differences consistently.

### P1: slowloris / missing admin and client read timeouts

`Session.receive` resets `heard_ns` on every successful `recv` even with only a partial frame (`server.blood:176-192`, `session.blood:151-154`), so a client sending one byte periodically can hold a connection forever. Admin connections also have no read/write timeout and can hold up to 64 slots; `parse_request` only rejects oversized requests after each read (`admin.blood:70-97`). Add partial-frame/inbox timeouts and admin request timeouts, and cap admin inbox memory per connection more tightly.

### P1: cluster peer timeout applies to all requests and link buffers

`Router.tick` marks a peer late if **any** call record exceeds `forward_timeout_ms`, including ACK/NACK replies, declares and credit changes (`router.blood:915-948`), and closes the whole link. Under disk stalls or a slow admin/snapshot operation this can cause link churn and fallback ordering breaks. Applying the timeout per request type and moving blocking I/O off-loop will make this much less fragile.

### P1: `Sub.done` can grow without bound with a stuck low offset

`Stream.done` is a sparse `Set<u64>` (`sub.blood:20`), but if offset 0 is stuck retrying/dead while consumers keep acking higher offsets, `done` grows to the full partition size. `snapshot` copies and sorts all of it (`sub.blood:520-535`), and `set_start` scans all of it on retention (`sub.blood:192-210`). Store completed ranges/bitmap or compact above a threshold; otherwise a single head-of-line poison message can become a memory and snapshot-size failure.

---

## Suggested order of work

1. Fix correctness/durability blockers: group-commit fsync failure handling; journal/checkpoint failure recovery; duplicate subscription topics; backlog/drain state; bounded delivery/outbox/peek memory.
2. Remove synchronous disk/logging work from the poll loop (roll/bury/snapshot/journal/stderr), and add backpressure byte limits.
3. Optimize the hot paths: settle dirty-set/timer heaps; token borrowing; batched record encoding/writes; delivery tail cache + batched reads; cluster placement cache/clone elimination/batched ACK accounting.
4. Split TUI/admin from the server package and split large files; gate heavy property/crash test matrices behind an explicit CI flag.
5. Add failure-injection tests for fsync errors in `Broker.commit`/`bury`/`journal`, duplicate subscribe topics, backlog drain after deferred confirms, oversized credit/outbox, and snapshot under load.
