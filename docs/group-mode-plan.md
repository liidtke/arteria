# Plan: `sync = "group"` optimizations (items 2–6)

Status: draft for review. Item 1 (the .NET client pipeline fix) is implemented; item 6.1 is
partly done: subscription journal syncs, dead-letter topic syncs and retention/expiry directory
syncs now run as auxiliary jobs on the flush thread, with completions applied on the loop.
Segment roll, state checkpoints and snapshots still sync on the loop. This document covers the
remaining broker, benchmark and latency work.

## Context and baseline

Group commit is deliberately stronger than RabbitMQ classic queues: group confirms only after
`fdatasync`, while classic queues confirm after the write and do almost no device flushes.

Current mixed-burst numbers show the gap:

- ~10,000 messages in ~0.17 s = ~60k msg/s, with 101 flushes.
- That is ~99 messages per fsync and ~1.7 ms per flush cycle.
- RabbitMQ classic runs ~100k msg/s with 0 flushes.

To beat RabbitMQ classic on burst throughput while keeping group durability, each fsync needs to
cover more messages or the fsync cycle needs to get shorter. The broker CPU in this test is only
0.06 s for 10k messages, so CPU is not the primary limit.

At steady 500 msg/s, group does one fsync per message (3,539 flushes for 3,500 messages) and p50
is ~1.05 ms; RabbitMQ classic p50 is ~0.18 ms. That difference is mostly the cost of durability,
not batching. The plan keeps that constraint explicit in item 6.

## Item 2: increase the group-commit window

Goal: let each connection keep more unconfirmed messages in flight so one fsync can cover more
messages.

Changes to evaluate:

1. Raise `[limits] max_inflight` from 256 to 1024 or 2048 in `broker/config.blood` and
   `deploy/arteria.toml` (and `deploy/container.toml` if it mirrors the limit).
2. Add a byte-based bound alongside the message count, or replace the message-only bound. Today
   1024 unconfirmed messages on one connection can hold a lot of memory; `max_outbox_bytes`
   bounds encoded replies, not pending inbound publishes.
3. Update `bench/Bench/Mixed.fs` (`PublishWindow = 256`) or make it a benchmark option so the
   effect can be measured. The broker setting alone does not change the benchmark because the
   bench client passes its own window.
4. Check `broker/session.blood`: `unconfirmed` counts messages across all PUBLISH frames on the
   session; verify the inbox/outbox high-water marks still bound memory when the message limit
   grows.
5. Check client buffers: the .NET client's `window` is now recreated from the WELCOME
   `max_inflight`, and the Blood client uses `session.max_inflight` as its publish window.

Acceptance criteria:

- A single connection can fill a group-commit batch up to the configured limit.
- Outbox/inbox memory stays bounded under a slow broker and large messages.
- Existing limits tests in `broker/session_tests.blood` and `broker/config_tests.blood` pass.
- Benchmark records messages per flush before and after at 256, 1024 and 2048.

Open questions: is 1024 enough, or should the default be driven by bytes? Is a separate
`max_inflight_bytes` key cleaner than changing `max_inflight` semantics?

## Item 3: continuous / coalescing group commit in the broker

Goal: remove the gap between an fsync finishing and the next fsync starting, and coalesce
commit points that queue up while the disk is busy.

Current flow:

- `start_flush` in `broker/core/settle.blood` returns `None` when `b.flushing.is_some()`.
- Publishes that arrive during a flush wait in `b.pending`.
- When the flusher finishes, it wakes the poll loop (`broker/flusher.blood`); the server calls
  `take_flushes`, applies `Broker.flushed`, and only the next `settle` starts another flush.

Proposed change:

1. Keep one active flush and a queued set of completed-but-not-yet-fsynced commit points.
   On settle, after `write_pending`, snapshot flush points even while a flush is running and
   enqueue a job for the next batch.
2. Let the flush worker take queued jobs without waking the poll loop between them. If several
   jobs cover the same descriptor before the worker starts the next fsync, merge them into one
   `fdatasync` covering the newest flush point.
3. Preserve ordering and failure rules:
   - one in-flight fsync per partition/descriptor, unless cumulative durable-point handling is
     designed and tested;
   - confirms remain in order;
   - a failed fsync rolls back only the affected partition from its last successful point and
     refuses the messages in the failed batch and in waiting batches, as today.
4. Keep the existing test hooks `settle_now` and `sync_due_now` working.
5. Extend `broker/core_tests.blood` flush tests:
   - second job queued while first is in flight;
   - two queued jobs on one fd coalesced into one fsync;
   - fsync failure on the first job while a second is queued;
   - shutdown waits for all queued jobs before closing files.
6. Extend `broker/failure_tests.blood` EIO sweep expectations if the number of flush operations
   changes.

Expected impact: removes the per-flush poll/reply round trip and keeps the disk busier when
publishers are faster than one fsync. Main gain is throughput at high concurrency; p99 should
also improve if the loop no longer misses the next flush point.

Risks: `broker/core/settle.blood` is the correctness center for crash safety; the queued-job
state must not let a later flush's success mark earlier records durable or bypass rollback.

## Item 4: reduce fsync fan-out and filesystem work

Goal: make each group commit cost fewer syscalls/tasks and less filesystem metadata work.

1. **Replace per-flush `par_map` task spawning.** `arteria.fsio.sync_all` in
   `broker/fsio.blood` uses `std.tasks.par_map` for multi-fd flushes. Evaluate:
   - a persistent fsync worker/thread pool instead of spawning tasks per flush;
   - `io_uring` `IORING_OP_FSYNC` submission/completion on Linux if Blood exposes the needed
     bindings.
   Measure first with `arteria_fsync_seconds` count/sum; for one or two fds this may be noise,
   for 6+ topics at high flush rates it may matter.
2. **Shared WAL / commit log (bigger structural option).** Append all records of a batch to one
   WAL file, do one `pwrite` and one `fdatasync`, confirm, then copy/apply into per-topic logs
   asynchronously and truncate the WAL; recover by replaying unapplied WAL records.
   - This targets btrfs where group burst writes ~1,789 B/msg versus ~52 B/msg for interval.
   - It is a substantial storage/protocol change: crash recovery, snapshots, retention and the
     `SimDisk` crash sweeps all need new cases.
   - Prototype only after items 2–3 show that batch size/loop overhead are no longer the limit.
3. **Alternative to a WAL:** fewer physical log files per broker/disk (for example multiplexed
   partitions in one segment file), or evaluate `syncfs` when the data directory is on a
   dedicated filesystem. `syncfs` flushes unrelated dirty data on shared filesystems and should
   not be the default.
4. **Preallocation.** Evaluate `fallocate`/preallocation to reduce allocation and inode-size
   metadata work in `fdatasync`. Must preserve the "torn record at tail is truncated on open"
   recovery contract and segment size accounting.
5. **Benchmark filesystems.** Rerun on XFS and ext4 as well as btrfs; btrfs log-tree commit cost
   is a large share of the current per-flush write amplification.

Acceptance criteria for any of these: crash matrices (`log_tests`, `topic_tests`,
`failure_tests`) pass unchanged or with added cases; group burst throughput improves without
regressing steady p99 or interval throughput.

## Item 5: optional commit delay / adaptive linger

Goal: give operators a way to trade confirm latency for larger groups when messages arrive in
small bursts or spread across many connections.

Proposed design:

- Add a config key such as `group_delay_us` (default 0) in `broker/config.blood` and
  `deploy/arteria.toml`, or an adaptive threshold: flush immediately when a batch already has
  at least `N` messages/bytes; otherwise wait up to `group_delay_us`.
- The flusher already has a thread and channel; a delay can be implemented there or by holding
  the first commit point until the deadline or until the next settle adds enough bytes.
- It must not delay `sync = "interval"` or `"off"` behavior.
- Add a test that confirms are held for the delay and then released together; existing group
  tests use default 0 and should not change timing assumptions.

Expected behavior:

- Helps bursts where the current batch starts small because one frame arrived first.
- Does **not** help steady 500 msg/s unless the delay approaches the 2 ms gap between messages,
  which would raise p50 from ~1 ms to ~2–3 ms. That is not desirable as a default.
- Make it off by default and document the latency trade-off in `docs/plan.md`/README if shipped.

## Item 6: keep the remaining syncs off the poll loop and set realistic latency goals

Goal: avoid stalls between group commits and make expectations explicit.

Work:

1. Move other synchronous fsyncs off the poll loop:
   - **Done:** subscription journal sync in `broker/core/settle.blood` (`journal`, every 200 ms)
     now queues an `AuxJob.Fds`; `State.sync_point`/`synced_to` keep later appends distinct from
     the completed flush.
   - **Done:** dead-letter topic sync in `bury` now queues `AuxJob.Fds` using snapshot flush
     points; success marks letters done and failure rolls back the copy and restores the letters.
   - **Done:** retention and expiry directory syncs (`Log.release_before` / `Log.expire_before`)
     now queue `AuxJob.Dirs` via `Log.take_dir_sync`.
   - **Still on the loop:** segment roll `sync_fd` + `sync_dir` in `broker/store/log.blood`,
     state checkpoints (`State.checkpoint`) and `Broker.snapshot`'s sync/copy (snapshot holds
     the loop for a consistent copy by design; rolldown/barrier and checkpoint concurrency need
     a separate design).
2. Add metrics/benchmark reporting for:
   - messages and bytes per group flush (not currently exposed);
   - flush count, `arteria_fsync_seconds` count/sum, and average batch size;
   - confirm latency distribution separately for bursts and steady traffic.
3. Document the durability comparison in the benchmark:
   - add a RabbitMQ quorum-queue or other fsync-before-ack class if available, or label group
     vs classic as unlike-for-like in table footnotes;
   - keep `interval` vs classic as the like-for-like comparison.
4. Decide and document the latency target:
   - steady 500 msg/s with group durability has a ~0.8–1.1 ms p50 floor on the tested disks
     because every message waits for a flush;
   - beating classic's p50 requires relaxing fsync (use `interval`), not a broker micro-optimization;
   - burst throughput can still beat classic once batching/pipelining is fixed.

## Suggested order after review

1. Item 2 (window/config/bench flag) + rerun benchmark.
2. Item 3 (continuous/coalescing flusher) + crash/failure tests.
3. Item 6.1 (move journal/DLQ/roll fsyncs off loop) and item 4.1 (measure/remove `par_map`
   overhead) if metrics show loop stalls or fsync scheduling overhead.
4. Item 5 (optional linger) only if real workloads still show small group batches.
5. Item 4.2 (shared WAL) only if btrfs write amplification remains the limiting factor.
