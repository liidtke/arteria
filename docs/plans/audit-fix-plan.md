# Plan: performance, code smells, and maintenance audit

Status: proposed
Date: 2026-12-29
Scope: follow-up audit across all Blood packages (`wire/`, `broker/`, `ctl/`, `tui/`,
`client/blood/`) and workspace/deploy files. Covers newly discovered correctness/safety bugs,
hot-path performance improvements (including unfinished items from `docs/performance-plan.md`
Phase 3), Blood idiom/style cleanups, and maintenance/CI gaps.

## Baseline

Measured on `BLOOD_TOOLCHAIN=0.0.25` (pinned in `workspace.blood`; host default is `0.0.26`):

- `blood lint`: `0` findings.
- `blood lint --dead`: `12` dead definitions (`116` lines) — 3 in `broker/log.blood`, 9 in
  `client/blood/`.
- `blood profile arteria.loadgen.main --alloc -- 500 off` (32,000 published, 28,800 delivered):
  - `29.60 ms` wall, `469.42M` insns, `226.8K` allocations (`125.2 MiB`), `3.0K` buffer copies.
  - Top broker allocation sites:
    - `decode_record` (`28.7 MiB` across `86.4K` allocs: body `to_vec`, headers `Vec`, `get_str`)
    - `deliver` growing `b.out` (`12.8 MiB` / `2,000x`, `elem=216B`)
    - `dedup` `SecureMap` rehash + `DedupSlot` + `Stored` (`8.0 MiB+`)
    - `Log.read_records` 1-element `Vec<Record>` (`3.7 MiB` / `28,800x`)
    - `Sub.pump_blocked` growing `Vec<Assign>` (`3.7 MiB` / `4,000x`, `elem=64B`)
    - `Sub.mark_done` growing `sub.changes` (`2.8 MiB` / `4,000x`, `elem=48B`)

## Non-goals

- Do not change the versioned wire protocol (`docs/protocol.md`) or on-disk segment/journal
  formats in this plan; zero-copy `DELIVER` stays in `docs/performance-plan.md` Phase 5.
- Keep correctness fixes, performance changes, and behavior-preserving cleanups in separate
  commits so each phase can be reviewed and profiled independently.

---

## Phase 0: Correctness, safety, and portability

Fix silent data loss, ABI/trap bugs, DoS allocations, and socket stalls before optimizing.

1. **Do not silently ACK or drop messages on storage read errors**
   - `broker/core/settle.blood:181-183,235-237`: `delivery()` collapses `.Err(Io | Corrupt)`
     from `read_from` into `.None`, and `deliver()` treats `.None` as retention deletion and
     calls `sub.ack(tag, consumer)`. Distinguish genuinely expired/missing records
     (`offset < topic.start(p)` or `.Ok([])`) from `.Err(e)`. On read error, log a storage
     error event and release/nack the lease (or pause delivery) without acking.
   - `broker/core/settle.blood:276-285`: `bury()` likewise turns `.Err(_)` into `[]` and marks
     the dead letter done without publishing to `$dlq`. On `.Err(e)`, call `restore_dead` and
     log the error.
   - **Tests:** add fault-injection tests in `broker/failure_tests.blood` and
     `broker/core_tests.blood` verifying an `Io`/`Corrupt` read error neither acks the message
     nor drops the dead letter.

2. **Fix macOS `statvfs` ABI layout and overflow check**
   - `broker/disk.blood:7-15,32-33`: `StatvfsBuf` declares `blocks`, `bfree`, and `bavail` as
     `u64`, but `fsblkcnt_t` is 32-bit (`u32`) on macOS (`arm64`/`x86_64`), shifting `bavail`
     onto inode counters. Split `StatvfsBuf` with `@target(os: "macos")` and
     `@target(os: "linux")` layouts and replace `buf.bavail * block` with
     `std.u64.saturating_mul(buf.bavail, block)`.

3. **Bound untrusted `Vec.with_capacity(n)` in wire and record decoders**
   - `wire/frame.blood:326,433,443,451,473` and `broker/store/record.blood:154`: cap
     pre-allocation with `std.num.min(n, r.remaining() / MIN_ELEM_BYTES)` so a tiny malformed
     frame with `n = 65535` cannot trigger multi-MiB allocations before failing `short()`.
   - **Tests:** add truncated high-count frame tests in `wire/frame_tests.blood` and
     `broker/store/log_tests.blood`.

4. **Guard truncated segment reads against `bounds_check` traps**
   - `broker/store/log.blood:642-648`: after `read_at(...)`, check
     `if buf.len() - at < RECORD_HEADER_LEN { fail .Corrupt(...) }` before calling
     `load_u32_be(buf, at)`.
   - **Tests:** add a truncated-segment read test in `broker/store/log_tests.blood`.

5. **Fix full-duplex socket stall / peer-link deadlock on partial writes**
   - `broker/server.blood:158-160,467`: `flush()` and `flush_link()` switch poll interest to
     `.Writable` only whenever `outbox` is non-empty, dropping `.Readable`. Two peer links
     writing simultaneously with full TCP send buffers can deadlock, and consumers cannot send
     ACKs while deliveries flush.
   - Watch `std.sys.Interest.both()` when `!outbox.is_empty() && !outbox_paused()`, `.Writable`
     only when `outbox_paused()`, and `.Readable` when `outbox.is_empty()`.
   - `broker/server.blood:303`: cap `on_admin` reads to `MAX_ADMIN_REQUEST + 1` (16 KiB)
     instead of reading a full `READ_CHUNK` (256 KiB) before checking the limit.

6. **Add timeouts to admin HTTP client**
   - `ctl/admin_client.blood:25-39`: pass an explicit connect timeout to `std.sys.Net.connect`
     and enforce a read/write deadline in `admin_exchange` so an unreachable broker cannot hang
     `arteria ctl --admin a,b` or freeze `arteria tui`.

**Gate:** `blood test`, `ARTERIA_TEST_FULL=1 blood test`, `blood check`, `blood lint`.

---

## Phase 1: Hot-path allocation and clone elimination

Capture a baseline before starting:
```sh
BLOOD_TOOLCHAIN=0.0.25 blood profile arteria.loadgen.main --alloc --save before-p1 -- 3000 off
```

1. **Replace string `dedup_key` with a `Copy` struct**
   - `broker/core/{types,publish,settle,open}.blood`: replace `dedup_key(topic, id) -> str`
     (`"$topic\n${id.hi}:${id.lo}"`, always >23B heap `str`, cloned 2–3x per publish) with
     `@derive(Copy, Eq, Hash) struct DedupKey { topic: u64, id: arteria.wire.Id }`, using the
     already-resolved topic index `ti: u64`.
   - Switch `b.dedup_order` to `std.VecDeque<DedupSlot>` for O(1) front eviction in
     `forget_old` without slice compaction (`publish.blood:28`).

2. **Remove `Pending.clone()` in `reply_all`**
   - `broker/core/settle.blood:6-11`: destructure `let Pending { conn, corr, outcomes, .. } = move taken`,
     read `let released = outcomes.len()`, and move `outcomes` into `publish_reply` with zero
     cloning.

3. **Batch `inbox.consume` in frame receive loops (fix O(N²) `memmove`)**
   - `broker/session.blood:188-204`, `broker/cluster/link.blood:125-137`,
     `client/blood/conn.blood:204-216`: track a cursor `at: u64` over `inbox.view_of()[at..]`
     and call `inbox.consume(at)` once after the decode loop (on `Conn`, keep `rx_pos: u64` and
     compact only when exhausted or before `recv_upto`).

4. **Eliminate double-encode and Vec churn in `Log`**
   - `broker/store/log.blood:381-402`: call `trim_tail(mut log, size)` first and encode
     directly into `log.tail` via `push_record(mut log.tail, ...)`, removing `log.scratch`.
   - `broker/store/log.blood:418,444,543`: shift `tail_pos` in place + `truncate` in
     `trim_tail`; replace `marks = marks.filter { ... }` in `write_pending` and `rollback` with
     in-place `retain` / `truncate`.

5. **Remove per-message `of_str` / `Bytes` allocations in hashing and ACL globs**
   - `broker/store/topic.blood:77`: change `std.hash.xxh64(std.bytes.of_str(key), 0)` to
     `std.hash.xxh64(key, 0)` (`str` auto-borrows to `[u8]`).
   - `broker/store/topic.blood:82-86`: replace `Bytes.with_capacity(16)` in `id_partition` with
     a stack `[u8; 16]` buffer.
   - `broker/config.blood:594-613`: add `if pattern == "*" { return true }` fast path and hoist
     `let p: [u8] = pattern; let n: [u8] = name` before the loop in `glob`.
   - `broker/subs/policy.blood:57`: hash stack bytes for `(salt, failures)` instead of
     formatting `"$salt:$failures"` + `std.bytes.of_str`.

6. **Reserve/reuse hot broker buffers and batch delivery reads**
   - `broker/core/settle.blood:232`: `b.out.reserve(assigned.len())` before pushing deliveries
     (cuts `12.8 MiB` / `2K` reallocs).
   - `broker/store/log.blood:619` & `broker/core/settle.blood:181,225`: add
     `Log.read_one(offset) -> Option<Record>` for single lookups and batch consecutive assigned
     offsets on the same `(topic, partition)` into one `read_from` call (finishes the read side
     of `docs/performance-plan.md` 3.2 and eliminates `28.8K` 1-element `Vec<Record>` allocs).
   - `broker/subs/sub.blood:282,451,575`: avoid cloning `topic: str` in every `Assign` (carry
     `stream: u64` or look up by stream index in `Broker`); reserve `out` in `pump_blocked`;
     reuse `sub.changes` capacity via `.clear()` after journaling instead of `std.mem.take`.
   - `broker/core/types.blood:80-94`: change `Histogram.counts` from heap `Vec<u64>` to inline
     `[u64; 15]` (`@derive(Copy)`).

7. **Eliminate cluster router multi-cloning**
   - `broker/cluster/link.blood:171`: move decoded `Frame` into `input.frames` instead of
     `f.clone()`.
   - `broker/cluster/router/publish.blood:8-15,37,49,69`: use `get_view` (and a non-string key)
     in `route()` so it stops cloning `Vec<u64>` per message; borrow `j.messages[i]` in
     `dispatch` instead of cloning; take `move messages` in `on_publish` and avoid keeping
     redundant copies for local `SELF_CONN` dispatches; replace `groups: Map<u64, Vec<u64>>`
     remove/insert/lookup with a flat `Vec<Vec<u64>>` sized to `r.up.len()`.
   - `broker/cluster/router/traffic.blood:119`: change `Router.on_link` to take `move f: Frame`
     and move `Delivery` without `delivery.clone()`.
   - `broker/cluster/router/credit.blood:207-225`: same flat `Vec<Vec<u64>>` grouping for
     `on_ack`.

8. **Reuse `Conn.tx` and move frames in the Blood client**
   - `client/blood/conn.blood:139,249,276,321,397`: keep a reusable `tx: std.bytes.Bytes`
     buffer on `Conn` (`tx.clear()` before encoding), and use `match move frame.body` in
     `unsolicited`, `request`, `next_delivery`, and `publish_window` to avoid cloning every
     received `Delivery`.

**Gate:**
```sh
BLOOD_TOOLCHAIN=0.0.25 blood profile arteria.loadgen.main --alloc --compare before-p1 -- 3000 off
BLOOD_TOOLCHAIN=0.0.25 blood test
```

---

## Phase 2: Algorithmic scaling (settle, event loop, admin, recovery)

Completes `docs/performance-plan.md` Phase 3.1 and removes O(N) / O(N²) loops in the poll loop,
admin endpoints, and startup recovery.

1. **Dirty subscriptions and deadline tracking (`broker/subs/sub.blood`, `broker/core/settle.blood`)**
   - Track dirty subscription indices in `Broker` (set on publish to a subscribed topic,
     ack/nack/credit/extend/attach/detach, or timer expiry) so `settle_rest` skips idle
     subscriptions.
   - Replace `Stream.ready: Vec<u64>` with `std.VecDeque<u64>` (eliminates O(N)
     `s.ready.remove(0)` in `next_shared`).
   - Maintain earliest lease deadline and earliest waiting retry deadline (or min-heaps) per
     `Sub` so `Sub.tick` and `promote` are O(1) when nothing is due.
   - Cache sorted consumer IDs in `Sub` (invalidate on attach/detach) and gate Ordered
     `rebalance()` behind a `needs_rebalance` flag; precompute per-consumer `owned: Vec<u64>`
     counts instead of calling O(streams) `owned_by()` inside `sort_by` and inner loops.
   - Skip exhausted streams inside `Shared` `pump_blocked` instead of rescanning from `sub.rr`
     every round.

2. **Eliminate `Map.remove` + `Map.insert` churn in `Server` and `Router`**
   - `broker/server.blood:245,351,422-437,564`: store `Session`s in a `Vec` slab indexed by
     `fd -> slot` (or mutate in place via `Map.values_view_mut` / `for_each_mut`), eliminating
     per-event and per-delivery `conns.remove(fd)` + `conns.insert(fd, move s)`.
   - Throttle `Session.tick` + `AdminConn` timeout sweeps and `Router.tick` to a periodic
     cadence (~50–100 ms) instead of running `keys_view().to_vec()` on every poll wakeup; skip
     `srv.admin` entirely when empty.
   - Cache `Link.writing` on `Link` (`broker/server.blood:466`) so `flush_link` only calls
     `epoll_ctl`/`kevent` when interest actually changes.
   - Replace `Router.consumers` remove/insert churn with a slot `Vec` and add a
     `peer_consumer_sub: Map<u64, u64>` lookup in `Broker` (`broker/core/consume.blood:69`).

3. **Keep admin, snapshot, logging, and recovery off the slow path**
   - `broker/manage.blood:477-490`: add `Log.timestamp_at(offset)` using `id_record` (header
     only, no body/headers decode) for `oldest_unfinished_ms`, and render `/metrics` directly
     into `std.bytes.Bytes` instead of cloning metric labels into temporary `Vec`s.
   - `broker/manage.blood:358`: stream files in 1 MiB chunks in `copy_tree` (`Broker.snapshot`)
     instead of `std.sys.Fs.read` loading full 64 MiB segments into RAM.
   - `broker/core/consume.blood:208-212`: trim `b.logs` with a single cut (or `VecDeque`)
     instead of an O(N²) `while` loop calling `b.logs.slice(1, ...)` per evicted entry.
   - `broker/manage.blood:206-216,301-303`: scan backwards in `log_entries` (avoid double-clone
     of all matches) and iterate `for record in move records` in `redrive`.
   - `broker/subs/state.blood:108-115,196-228`: replace `"$topic/$partition"` `Map`
     remove/reinsert in `replay_journal` with `Vec<Building>` + index map, and move out in
     `finished()` instead of deep-cloning via `all.lookup(k)`.
   - `broker/log_export.blood:210-244,376,425` & `broker/server.blood:371`: replace poll-thread
     `Mutex` locks on `LogExportStats` with `Atomic<u64>` counters (and drop redundant
     `h.metrics()` in `log_events`), hoist `Vec.with_capacity(1)` out of `wait_io`'s loop, and
     avoid copying `payload` via `of_str` when `!gzip`.

**Gate:** `sub_property_tests.blood` (`Sub.audit`), `router_tests.blood`, `ARTERIA_TEST_FULL=1 blood test`,
plus a many-idle-subscriptions `arteria.loadgen.main` profile comparison.

---

## Phase 3: Blood idioms and code hygiene

Behavior-preserving cleanups aligned with `.kiro/skills/blood/SKILL.md`, `references/traps.md`,
and `blood guide style`.

1. **Modernize syntax and visibility**
   - Replace legacy `|...|` closures with `{ ... => ... }` in `broker/log_export.blood:213-244`
     and `tui/run.blood:47,51`.
   - Add `priv` to internal types and constants in `tui/model.blood`, `tui/paint.blood`, and
     `tui/run.blood`.
   - Replace magic ASCII literals `32`/`9` with `' '`/`'\t'` in `broker/log.blood:124,126`;
     remove stray semicolons in `broker/server.blood:217-218`; replace `r.is_err()` + `r.err()`
     with `if r is .Err(e)` in `client/blood/conn.blood:88-89,141-142`.

2. **Sweep silent clones, redundant allocations, and repeated `.byte(i)`**
   - Replace `keys_view()` + `lookup(k)` re-hash loops with `for_each` / `values_view()` across
     `broker/subs/sub.blood`, `broker/subs/state.blood`, and `broker/cluster/router/`.
   - Remove `without_last` (`broker/core/declare.blood:52`, use `v.truncate(v.len() - 1)`),
     replace `out.slice(0, ...)` with `out.truncate(...)` (`broker/log.blood:259`), replace
     `ready.filter` (`sub.blood:216`) and `spans.to_vec().filter` (`ranges.blood:29`) with
     in-place `retain`/single-pass loops, and short-circuit `RangeSet.drop_below` when `i == 0`.
   - Remove redundant `.trim().clone()` / `.trim_end().clone()` (`broker/config.blood:543,565,566`,
     `broker/log.blood:390,399,401`, `tui/console.blood:77,118`) and unnecessary
     `std.bytes.of_str(...)` calls (`broker/config.blood:207`, `broker/core/open.blood:22`,
     `broker/topology.blood:148`, `broker/main.blood:80`, `ctl/admin_client.blood:34`,
     `ctl/ctl.blood:328`, `broker/cluster/router/types.blood:27`).
   - Use `stream_topics[i]` instead of re-hashing `sub.topic(i)` (`broker/core/open.blood:96,102`,
     `broker/core/settle.blood:407`), use index helpers instead of re-hashing names in
     `broker/manage.blood:141,169`, and switch `consumes_on` (`broker/core/types.blood:254`) to
     `consumer_ids_view()`.
   - Hoist `let b: [u8] = s` before byte-scanning loops in `wire/types.blood:160`,
     `broker/admin.blood:45`, `broker/log.blood:124-188`, `broker/log_export.blood:29-119`, and
     `ctl/ctl.blood:82` (rewrite `percent_encode` to build into `std.bytes.Bytes`).
   - Eliminate per-frame row clones in `tui/paint.blood:392-578`, cap `u.console_history` in
     `tui/console.blood:83`, and fix byte-length vs `str_width()` truncation in
     `tui/paint.blood:600`.

3. **Replace stringly-typed state and deduplicate helpers**
   - Introduce `@derive(Copy, Eq, Ord)` enums for `LogLevel`, `LogFormat`, and `ClientPhase`
     (formatting to wire/JSON strings only at output boundaries), and store `Token.digest` as
     `[u8; 32]` (`broker/config.blood:13`).
   - Deduplicate `hex_value` (`broker/admin.blood`, `broker/log.blood`, `broker/log_export.blood`),
     `seconds`/`micros_as_seconds` (`broker/manage.blood`), the 20-digit segment name parser
     (`broker/store/seal.blood`), and the `std.mem.replace<Option<Conn>>` error-handling wrapper
     in `client/blood/client.blood`.
   - Deduplicate topic lists in `Client.declare_subscription_with` (`client/blood/client.blood:263`)
     to match broker `distinct_topics`.
   - Remove the 3 dead functions in `broker/log.blood` (`log_line`, `log_event`, `log_info`).
   - Handle `f.done.try_send(...)` explicitly in `broker/flusher.blood:61` (or document/assert
     infallibility with `Channel.new(0)`).

**Gate:** `blood check`, `blood lint`, `blood lint --dead`, `blood test`.

---

## Phase 4: Maintenance, CI, config sync, and test coverage

1. **Toolchain & version alignment**
   - Upgrade `workspace.blood`, `package.lock`, `Dockerfile`, `README.md`, `AGENTS.md`, and
     `.kiro/skills/blood/` together from `0.0.25` (and stale `v0.0.22` note in `SKILL.md`) to
     Blood `0.0.26` once verified clean under `0.0.26`.
   - Align `Dockerfile` `ARG VERSION=0.0.2` with `package.blood` (`0.1.0`) and
     `broker/log.blood` `SERVICE_VERSION`.

2. **Sync `deploy/container.toml` with `broker/config.blood`**
   - Add the 4 missing keys (`max_credit`, `max_outbox_bytes`, `disk_free_limit`,
     `tail_cache_bytes`) to `deploy/container.toml` and extend `broker/config_tests.blood` so
     both `deploy/arteria.toml` and `deploy/container.toml` are parsed and checked in tests.

3. **Add CI verification and lint configuration**
   - Add `.github/workflows/ci.yml` running `blood check`, `blood lint`,
     `ARTERIA_TEST_FULL=1 blood test`, `blood build arteria.main`, and
     `cd client/dotnet && dotnet test` on pushes and pull requests.
   - Add a workspace `blood-lint.json` so lint expectations are explicit and enforced in CI.

4. **Close test and contract gaps**
   - Add a broker <-> `arteria.cli` JSON contract test encoding `broker` admin responses and
     decoding them into `ctl/types.blood` structs so duplicated DTOs cannot silently drift.
   - Move inline tests out of `client/blood/conn.blood:475-501` into
     `client/blood/client_tests.blood` and add offline tests covering the 9 untested public
     `arteria.client` methods (`is_connected`, `send`, `credit`, `unsubscribe`, `ack_many`,
     `extend`, `Config.default`, `Conn.session`, `Conn.ping`), clearing `blood lint --dead`.
   - Consolidate the 7 copy-pasted `ARTERIA_TEST_FULL` helpers into a single shared test
     utility (or tiny helper module).
   - Document `SyncMode.Ordered` vs `SyncMode.Stable` macOS durability trade-off in
     `broker/fsio.blood` and `README.md` (or expose a config option if macOS durability is
     targeted).
   - Optional follow-up: move `arteria tui` admin polling onto a background thread/channel so
     slow admin responses never stall keyboard input.

**Gate:**
```sh
blood check
blood lint
blood lint --dead
ARTERIA_TEST_FULL=1 blood test
blood build arteria.main
(cd client/dotnet && dotnet test)
```
