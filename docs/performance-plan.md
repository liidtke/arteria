# Plan: performance and maintenance after v1

Status: phases 1, 2 and 4 done; phase 3 mostly done (3.1 not started); phase 5 not started.
Date: 2026-12-28
Scope: changes suggested by comparing Arteria with Kafka and RabbitMQ, ordered by the
benchmark (`bench/results/tables.md`) and by what the code does today. Items already fixed in
`docs/high-priority-plan.md` are not repeated; items it deferred are ranked here.

## 1. Where Arteria stands

- A partitioned segment log per topic (Kafka's storage) with per-message delivery state per
  subscription (a RabbitMQ queue's semantics: leases, retries, dead letters).
- One poll thread owns all state; fsyncs run on pool threads but the loop waits for them.
- Against RabbitMQ 4.3 on one machine: about 1/40 of the idle memory, 3 to 9 times less CPU,
  and with `sync = "interval"` about 1.5 times the burst throughput. Weak spots: `sync = "group"`
  at low rates (one device flush per message, 86 KB of block writes per message on btrfs) and
  p99 latency while the loop waits for a flush.

## 2. Phases

### Phase 1: restart and correctness (small, contained)

1. **Deduplication survives a restart.** Kafka restores its idempotent-producer state from
   snapshots next to the log. Arteria's ids are already in every record, so `Broker.open`
   rebuilds the window by reading the newest `dedup_max` records of each partition that are
   younger than `dedup_window_ms`. Without it, the Works outbox replay that follows a broker
   restart is stored twice.
2. **Fast recovery.** Kafka keeps an index file per segment and scans only past its recovery
   point. Arteria writes a `<base>.idx` summary when a segment seals (its next offset, size,
   newest timestamp and index marks, with a CRC) and trusts it at open when its size matches the
   segment, so sealed segments are not read at all. The last segment is still scanned, in
   chunks instead of read whole, so opening never holds a 64 MiB segment in memory. A missing,
   damaged or stale summary falls back to the scan and is rewritten.
   Trade-off (Kafka's too): a bad record in a sealed segment that has a summary is found when
   it is read, not at open.
3. **Sticky ordered assignment.** `plan.md` 3.2 promises sticky round-robin; the code assigns
   partition `i` to consumer `i % n`, so one consumer joining or leaving moves most partitions,
   and each move waits for the partition's in-flight message. Each stream now keeps its owner;
   a rebalance moves only the partitions needed to even out the counts, and only once they have
   nothing in flight (Kafka's cooperative sticky assignor).

### Phase 2: measure, then take fsyncs off the loop

1. Metrics: fsync duration histogram, settle duration histogram, age of the oldest unacked
   message per subscription, dedup table size.
2. Pipelined group commit: start the flush off the loop, keep reading the next batch, confirm
   when the flush completes (RabbitMQ quorum queues' shared WAL process works this way).
3. Rerun the `group` benchmark on ext4 or XFS: btrfs writes its log tree on every fsync.

### Phase 3: hot paths, with `blood profile`

1. Settle work proportional to what changed: dirty subscriptions, a min-heap for retries and
   lease deadlines, a deque for due retries (Kafka's timing-wheel purgatory).
2. A bounded tail cache per partition and one read per `pump` batch instead of per message.
3. One `pwrite` per partition per `PUBLISH`; later a batch record format (Kafka record batches).
4. Range sets for `Stream.done`, so one stuck message does not grow it with every later ack.
5. Monotonic time for leases, retries and the dedup window; wall time only where persisted.

### Phase 4: maintenance

1. Move `ctl` and the TUI out of the `arteria` package.
2. Split `core.blood` and `router.blood` along their sections; let the router call the local
   broker directly instead of through a wire-encoded self link.
3. Fast default test seeds; full property and crash matrices behind a CI flag.
4. Memory and disk alarms (RabbitMQ's `vm_memory_high_watermark`, `disk_free_limit`): byte
   limits on outboxes that pause reading publishers.

### Phase 5: zero-copy delivery

`DELIVER` as a small header followed by the stored record bytes, sent with a plain copy or
`std.sys.Net.sendfile` (Kafka's disk format is its wire format). A protocol change: `docs/protocol.md`,
`wire/`, `Wire.fs` and `testdata/frames/` together.

## 3. Not planned

- Kafka's offset-only consumer groups: Works needs per-message retries and dead letters.
- Raft or quorum replication (`docs/cluster.md` section 2).
- A shared WAL across topics: parallel fsyncs already cost about one flush per batch.

## 4. Phase 1 status

| Item | Status |
| --- | --- |
| 1.1 dedup rebuild | Done. `recall_ids` in `core.blood`, using `Log.recent_ids` (ids only, segments older than the window skipped). `Broker.open` takes `now_ms`. Tests in `core_tests.blood`: a replay after a restart gets the first outcomes and is stored once, ids past the window are forgotten, and after a power loss only what the disk kept is remembered (group: the confirmed id; interval: the lost record is stored again). Removing the rebuild fails both. |
| 1.2 segment summaries, chunked scan | Done. `broker/store/seal.blood`; `roll` writes the summary after the segment's fsync and before the new segment's directory sync; retention removes it before the segment; open removes strays and rewrites damaged ones. Tests in `store/log_tests.blood`: a damaged sealed record fails its read and, once the summary is gone, the open; damaged and stray summaries; `expire_before` from summaries; a summary left on what is again the last segment after a crash during a roll is not trusted (trusting it fails the test). The crash matrices pass unchanged. Not measured yet: restart time on a large data directory. Not done: a clean-shutdown marker to skip scanning the last segment. |
| 1.3 sticky ordered assignment | Done. `Stream.owner` and `rebalance` in `subs/sub.blood`; `audit` now checks that every ordered lease is held by its partition's owner. Test in `sub_tests.blood`: of six partitions over three consumers, one leaving moves only its two, one joining moves two. Releasing a partition with a message in flight fails the property test. |

## 5. Phase 2 status

| Item | Status |
| --- | --- |
| 2.1 metrics | Done. `arteria_fsync_seconds` and `arteria_settle_seconds` histograms (buckets 50 µs to 1 s), `arteria_subscription_oldest_unfinished_seconds`, `arteria_dedup_ids` (`manage.blood`; `Broker.metrics` takes `now_ms`). Tests in `core_tests.blood` and `admin_tests.blood`. |
| 2.2 pipelined group commit | Done. `broker/flusher.blood` runs topic fsyncs on a thread fed by a channel and wakes the poll loop through a `std.sys.Waker`; the core splits the commit into `settle_async` (start a flush) and `flushed` (apply its answer). One flush at a time: publishes that arrive meanwhile wait for the next one, so confirms stay in order and a duplicate of a message being flushed is not confirmed before it. A failed fsync cuts the partition back (`rollback_partition`) and refuses the lost messages in the flushed batch and in those waiting behind it; if the segment rolled during the flush, only the batch is refused. Retention waits while a flush runs, and shutdown joins the thread before files close. The interval flush runs there too. Not moved in phase 2: dead letter, journal, roll and snapshot fsyncs (dead letter, journal and retention directory syncs later moved to the flusher as auxiliary jobs; roll, checkpoint and snapshot fsyncs remain on the loop). Tests: four async cases in `core_tests.blood` and flush points in `log_tests.blood`/`topic_tests.blood`; starting a second flush while one runs, or not refusing the waiting publishes, fails them. |
| 2.3 XFS run | Done, below. |

### Benchmark: btrfs and XFS, before and after 2.2

`bench/run.sh --suite mixed --scale 0.25 --idle 2 --settle 1000 --runs 3 --brokers arteria,arteria-interval`, medians of 3 runs, 2026-12-28. Before is the binary from the start of this plan; after is phase 2. btrfs is on the NVMe (Kingston SNV3S1000G), XFS on a SATA SSD (WD Green 1 TB, `/media/Backup/podman-volume`), so the file system comparison also changes the device. Full tables: `bench/results/phase2/{btrfs,xfs}-{before,phase2}/tables.md`.

| | btrfs before | btrfs after | XFS before | XFS after |
| --- | ---: | ---: | ---: | ---: |
| **group, burst** msg/s | 58,736 | 72,306 | 51,375 | 65,661 |
| group, burst confirm p99 (ms) | 6.39 | 6.02 | 12.14 | 5.59 |
| **group, backlog** msg/s | 70,230 | 84,583 | 56,747 | 71,593 |
| **group, steady 500/s** confirm p50 / p99 (ms) | 1.05 / 2.08 | 1.05 / 2.15 | 0.82 / 2.50 | 0.81 / 2.54 |
| group, steady block writes per msg (bytes) | 81,388 | 76,622 | 7,158 | 7,327 |
| group, steady device flushes | 3,534 | 3,549 | 7,121 | 7,126 |
| **interval, burst** msg/s | 179,852 | 182,851 | 195,710 | 214,359 |
| interval, burst confirm p99 (ms) | 2.86 | 2.19 | 4.49 | 2.05 |
| **interval, backlog** msg/s | 242,572 | 244,643 | 257,437 | 290,047 |
| **interval, steady** confirm p99 (ms) | 1.09 | 0.44 | 15.96 | 2.71 |

- The flush thread raised `group` throughput by 20 to 28% under load on both file systems: the loop reads and stores the next batch while the disk flushes.
- At a steady 500 msg/s nothing changed for `group`: messages arrive 2 ms apart and a flush takes about 1 ms, so each still gets its own flush. Only a deliberate commit delay would batch them; that trades latency and is not done.
- `interval` p99 dropped where the 100 ms fsync used to block the loop (btrfs steady 1.09 to 0.44 ms).
- XFS writes 7 KB of block I/O per durable message against btrfs's 77 to 81 KB (the btrfs log tree commit), but issues two device flushes per fsync. On this SATA device one run in three had 150 to 250 ms stalls (the steady p99 ranges), with either binary.

## 6. Phase 3 status

Profiled with `broker/loadgen.blood`, a socket-free driver of `Broker` with the bench's message mix (`blood profile arteria.loadgen.main --lines -- 3000 off`; the SIGPROF sampler needs `libprof.so`, built from the Blood checkout with `sh tools/prof/build.sh DIR` and `PROF_DIR=DIR`). The first profile: 60% in libc, mostly one `pwrite` per record, 17% CRC-32C, and 1.35 GiB allocated by the 8 KiB read buffer of every delivery. A build that skipped the writes ran in half the time.

| Item | Status |
| --- | --- |
| 3.1 settle work proportional to change | Not started: with two subscriptions the profile does not show it; needs a scenario with many idle subscriptions first. |
| 3.2 tail cache | Done. Each partition keeps its newest records as encoded (`Options.tail_bytes`, config `[defaults] tail_cache_bytes`, default 128 KiB); reads from it skip `pread` and the CRC check. Trimmed by halves; rollback, a failed write and retention keep it consistent. Test: `log_tests.blood` runs 30 seeds of random appends, syncs, rollbacks and retention against a log without a cache and checks every read agrees; leaving the tail alone on rollback fails it. |
| 3.3 one write per partition per settle | Done. `Log.append` only encodes into the tail; `Log.write_pending` writes everything appended since in one `pwrite`, called by the broker at the start of each settle (`write_pending` in `core.blood`) and by `sync`, `roll` and `close`. Records not written yet are read from the tail only. A failed write cuts the file back, forgets those records and refuses their messages (`EVENT_STORAGE_WRITE_FAILED`); the EIO fault sweep in `failure_tests.blood` fails if it does not. |
| 3.4 range sets for `Stream.done` | Done. `broker/subs/ranges.blood`: sorted, disjoint `Span`s with a count, binary search for `contains` and `insert`, `take_from` to move the floor in one step, `drop_below` for retention. `Stream.done` and the replay's `Building.done` use it; `StreamState.done` is a list of spans. `state.snap` is now format version 2 (done as `from`/`to` pairs); version 1 snapshots are still read, and a broker before this change refuses a version 2 snapshot. Tests: `ranges_tests.blood` checks the set against a plain `Set` over 59 random runs; `sub_tests.blood` shows 9,999 acks behind a stuck message at the floor kept as one span; `state_tests.blood` reads a hand-built version 1 snapshot. The load generator is unchanged (165 ms). |
| 3.5 monotonic time | Done. `broker/clock.blood`: `SteadyClock` reads the wall clock once at start and advances by the monotonic `std.sys.Clock.now()`; the server passes it to the broker and router for everything (leases, retries, sync and journal intervals, retention cadence, forward timeouts, the dedup window), so a wall clock step does not move them while the broker runs. Persisted times (record timestamps, retry due times) stay close to wall time; a restart anchors to the wall clock again, so a step made while the broker ran shows in timestamps after the restart and moves retries stored before it by the step. Log line timestamps still read the wall clock. Tests in `clock_tests.blood`. |

Load generator, 3,000 rounds of 64 messages, no fsync: 421 ms before, 164 ms after (instructions 3.6 B to 2.9 B, cycles 1.09 B to 0.73 B), same output.

Benchmark on btrfs, phase 2 against phase 3, both run after a reboot, same flags as phase 2 (`bench/results/phase3/btrfs-{phase2,phase3}/tables.md`):

| | phase 2 | phase 3 |
| --- | ---: | ---: |
| group, burst msg/s | 76,082 | 91,474 |
| group, backlog msg/s | 79,869 | 97,323 |
| group, burst confirm p50 / p99 (ms) | 3.01 / 4.33 | 2.43 / 4.27 |
| interval, burst msg/s | 175,093 | 350,834 |
| interval, backlog msg/s | 247,143 | 506,639 |
| interval, burst confirm p50 / p99 (ms) | 1.28 / 3.29 | 0.58 / 1.35 |
| interval, burst CPU-s per 100k msgs | 0.50 | 0.20 |
| drain msg/s (interval) | 379,191 | 441,249 |
| steady 500/s, group confirm p50 (ms) | 1.06 | 1.05 |
| RSS peak, burst (MiB) | 10.4 | 11.2 |

The steady case is still one fsync per message under `group`; the extra 0.8 MiB is the tail caches.


## 7. Phase 4 status

| Item | Status |
| --- | --- |
| 4.1 packages | Done. `ctl/` is package `arteria.cli` (`admin_client.blood`, `ctl.blood`, `types.blood`, `ctl_tests.blood`): the admin HTTP client, `ctl`, and client-side JSON copies of the admin API types. `tui/` is package `arteria.dashboard` (`model/console/paint/keys/run.blood`, `tui_tests.blood`). `broker/` keeps only the binary dispatch and broker/admin API; `workspace.blood` lists both packages. `blood test ctl tui` passes. |
| 4.2 split + direct local broker | Done. `broker/core/` is split into `types`, `open`, `declare`, `publish`, `consume`, `settle` and `inspect`; `broker/cluster/router/` into `types`, `publish`, `credit`, `traffic` and `audit`. The router calls the local broker directly for its own node (`Router.send` invokes `Broker.handle` in process as `SELF_CONN` with the peer token); local nodes no longer appear in `LinkOut`, server `route_links`, or the test pump. `Router.take_local` makes the server settle again when a direct call queued local broker output. `router_tests.blood` passes. |
| 4.3 fast default tests, CI flag | Done. Default tests use small matrices; `ARTERIA_TEST_FULL=1` runs the full property and crash matrices (sub property, log/topic/state/ranges crash sweeps, failure fault sweeps, router simulation and power loss). Constants are named in each test file and assertions scale with the seed count. Default `blood test` and `ARTERIA_TEST_FULL=1` both pass; the full run was checked with `BLOOD_NO_VERDICT_CACHE=1`. |
| 4.4 memory and disk alarms | Done. `[limits] max_outbox_bytes` (default 8 MiB) is the outbox high-water mark: `Session` and cluster `Link` pause reads at the mark and resume at half; the broker skips paused client connections' consumers through `Sub.pump_blocked`, and all local client reads pause while a peer link is saturated. `[limits] disk_free_limit` (default 1 GiB) is probed every second from the data directory with POSIX `statvfs` (`broker/disk.blood`, `statvfs` declared in `ffi.symbols`); publishes return `Full` and `/ready` answers 503 while free bytes are below it. Tests: session high/low hysteresis, paused consumer delivery, disk alarm publish refusal and `/ready`, and the host disk probe. |
