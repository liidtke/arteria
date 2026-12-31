# Plan: reliability, fault tolerance, and single-node stability

Status: proposed
Date: 2026-12-31
Scope: fault tolerance, error recovery, and single-node stability across the Arteria broker
(`broker/store/`, `broker/subs/`, `broker/core/`, `broker/{server,session,manage}.blood`) and
all client libraries (`client/blood/`, `client/dotnet/Arteria.Client/`,
`client/dotnet/Arteria.Client.CSharp/`, `client/dotnet/Arteria.Wolverine/`,
`client/dotnet/Arteria.Wolverine.CSharp/`).

## Goals

- Eliminate broker crashes (`u64` underflow traps, OOM on corrupt records), silent data loss
  (cross-restart tag aliasing), and permanent partition wedges on transient disk errors.
- Guarantee clean error recovery under single-node failure modes: disk full (`ENOSPC`),
  transient I/O errors, fd exhaustion (`EMFILE`), slow/stalled clients, half-open TCP links,
  and single-node broker restarts.
- Keep F#, C#, Wolverine, and Blood clients at reliability parity.

## Non-goals

- Do not change the versioned wire protocol (`docs/protocol.md`) or on-disk segment/journal
  formats. All fixes preserve wire compatibility and existing golden frames in
  `testdata/frames/`.
- Keep each phase in independent, reviewable commits with regression/crash/property tests.

---

## Phase 0: Broker P0s — crashes, consistency, and permanent wedges

Fix bugs that can abort the broker, promote refused writes, or permanently wedge a partition
on a single node.

1. **Evict expired leases in `Sub.set_start` and guard `mark_done` / `record_failure` against `floor`**
   - **Files:** `broker/subs/sub.blood:233, 324-339, 405-410, 429-444, 887-891`; caller
     `broker/core/settle.blood:760`.
   - **Bug:** When `max_age_ms` removes a sealed segment whose offsets are still leased,
     `Sub.set_start` advances `s.floor = start` and strips `done`/`failures`/`waiting`/`dying`/
     `ready`, but leaves expired offsets in `s.inflight` and `sub.leases`. A subsequent `ACK`
     inserts `offset < s.floor` into `s.done`, causing `Sub.lag()` (`s.end - s.floor -
     s.done.len()`) to underflow `u64` and trap/abort the broker on `/metrics` or
     `/api/subscriptions`. A `NACK` or expiry re-inserts the expired offset into
     `waiting`/`dying`.
   - **Fix:** In `Sub.set_start`, remove leases with `l.stream == stream && l.offset < start`
     (removing from `s.inflight`, decrementing consumer `held`, recomputing
     `earliest_lease_ms`). Guard `mark_done` and `record_failure` with
     `if offset < sub.streams[stream].floor { return }`.
   - **Tests:** Add unit and property test coverage in `broker/subs/sub_tests.blood` and
     `broker/subs/sub_property_tests.blood` (`Sub.audit` after `set_start` with active leases,
     followed by `ack`, `nack`, and `tick` expiry + `lag()`).

2. **Remove partial segment file on `create_segment` failure during `Log.roll`**
   - **Files:** `broker/store/log.blood:140-153, 359-372`.
   - **Bug:** `create_segment` opens `<base>.log` with `.ReadWriteCreateNew`. If
     `write_header`, `sync_fd`, or `sync_dir` fails (e.g. transient `ENOSPC`/`EIO`), `fd` is
     closed without removing the partial file. Every future `roll()` retries
     `.ReadWriteCreateNew` on the same path and fails `AlreadyExists` permanently until
     restart.
   - **Fix:** On error after opening `fd` in `create_segment`, close `fd` and best-effort
     `std.sys.Fs.remove(path)` before failing.
   - **Tests:** Add a `SimDisk` fault-injection test in `broker/store/log_tests.blood` failing
     the header write/sync during `roll()`, then verifying subsequent appends succeed once the
     fault clears.

3. **Quarantine partitions when `Log.rollback` fails under `sync = "group"`**
   - **Files:** `broker/core/settle.blood:161-168`, `broker/store/log.blood:538-558`.
   - **Bug:** If `fdatasync` fails in `finish_flush` and `rollback_partition` fails
     (`truncate_fd` returns `Err`), `Log.rollback` returns early without resetting
     `next`/`size`/`tail`/`pending_from`. `finish_flush` still refuses those publishes
     (`Internal`), removes them from `b.dedup`, and re-inserts `part.topic` into `b.dirty`. The
     next flush syncs and delivers those refused records as ghosts.
   - **Fix:** Track a `needs_rollback: bool` (or quarantine state) on `Log` when `truncate_fd`
     fails; refuse new appends with `Internal` and retry `rollback` on the partition before
     allowing any future `flush_point` to advance `synced_next`.
   - **Tests:** Add a `SimDisk` crash/fault test in `broker/failure_tests.blood` failing both
     `fdatasync` and `truncate`, asserting refused records are never delivered on subsequent
     publishes/flushes and that recovery succeeds once `truncate` succeeds.

4. **Validate record length before allocating in runtime log reads**
   - **Files:** `broker/store/log.blood:612-620` (`read_one`), `653-661` (`timestamp_at`),
     `734-742` (`read_records`).
   - **Bug:** All three functions read `len: u32` from disk and pass `RECORD_HEADER_LEN + len`
     into `read_at` without bounding against the remaining segment size (`end - (file_at +
     at)`). A bit-flip in `len` triggers up to a 4 GiB allocation (OOM kill) instead of
     `Error.Corrupt`.
   - **Fix:** Check `if RECORD_HEADER_LEN + len > end - (file_at + at) { fail .Corrupt(...) }`
     (matching `scan_segment` at line 186) before calling `read_at`.
   - **Tests:** Add a corrupt-length record test in `broker/store/log_tests.blood` covering
     `read_one`, `timestamp_at`, and `read_records`.

5. **Fix `$dlq.*` fsync rollback and `retain()` fd-close race with `dlq_flights`**
   - **Files:** `broker/core/settle.blood:277-296, 701-702`.
   - **Bug:**
     - `aux_done` restores dead letters on `$dlq.*` fsync failure without calling
       `rollback_partition`, causing duplicates on retry.
     - `retain()` guards on `if b.flushing.is_some() { return }` but ignores
       `!b.dlq_flights.is_empty()`, allowing a sealed `$dlq.*` segment fd to be closed while
       `aux_worker` is calling `fdatasync` on it.
   - **Fix:** Call `rollback_partition` on `$dlq.*` fsync failure in `aux_done` (sharing the
     quarantine behavior from item 3), and guard `retain()` with
     `if b.flushing.is_some() || !b.dlq_flights.is_empty() { return }`.
   - **Tests:** Add fault tests in `broker/failure_tests.blood` covering failed `$dlq.*` fsync
     (verifying no duplicate dead letters after retry) and `retain()` while `dlq_flights` is
     non-empty.

**Gate:**
```sh
blood test broker/subs/sub_tests.blood
blood test broker/subs/sub_property_tests.blood
blood test broker/store/log_tests.blood
blood test broker/failure_tests.blood
ARTERIA_TEST_FULL=1 blood test
blood check && blood lint
```

---

## Phase 1: Broker server, admin/manage, checkpoint, and graceful shutdown

Eliminate single-node poll-loop stalls, connection slot leaks, admin races, and shutdown
edge cases.

1. **Bound `.Closing` lifetime and prevent `outbox_paused` from starving `PONG`/`ACK`**
   - **Files:** `broker/session.blood:258-281`, `broker/server.blood:672`.
   - **Bug:**
     - `Session.tick` is a no-op in `.Closing`; a dead/half-open client with a full send buffer
       holds its fd, outbox RAM, and `max_connections` slot until OS TCP timeout (~15 min).
     - When `s.outbox_paused()` is true, `on_client` stops reading from the socket altogether,
       blocking incoming `PONG`s and `ACK`s and causing spurious heartbeat-timeout disconnects
       on shared pub+sub connections.
   - **Fix:**
     - Record `closing_since_ms` on entering `.Closing` and force-close after a bounded deadline
       (e.g. `CLOSING_TIMEOUT_MS = 10_000`) in `Session.tick`.
     - Document or refine backpressure so control/settlement frames (`PONG`, `ACK`, `NACK`,
       `EXTEND`, `CREDIT`) are still drained up to a bounded inbox cap, or pause only delivery
       enqueuing rather than halting socket reads while `inbox` is below cap.
   - **Tests:** Add tests in `broker/session_tests.blood` verifying `.Closing` timeout closes a
     stalled peer and that `PONG`/`ACK` progress under outbox backpressure.

2. **Handle `EMFILE`/`ENFILE` in `accept_all` and `accept_admin` without busy-spinning**
   - **Files:** `broker/server.blood:591-621, 692-714`.
   - **Bug:** Swallowing `accept_nonblocking` errors silently causes level-triggered epoll to
     re-fire `LISTENER` on every wakeup at 100% CPU when the fd limit is hit.
   - **Fix:** Distinguish `WouldBlock` from resource-exhaustion errors (`EMFILE`/`ENFILE`),
     emit a rate-limited `error` log event, and temporarily suspend listener interest until the
     next tick (`TICK_MS`) or after a connection closes.

3. **Make `Broker.replay`, `Broker.snapshot`, and `Broker.redrive` safe under load**
   - **Files:** `broker/manage.blood:297-328, 398-412, 446-508`.
   - **Fixes:**
     - `Broker.replay`: reject (`Busy` / 503) or drain while `b.state_sync_flight.is_some()` so
       `state.checkpoint()` cannot truncate `state.log` under `aux_worker`; perform
       `state.append` + `state.sync` **before** mutating `sub.replay(floors)` so an I/O error
       never leaves in-memory state diverged from disk.
     - `Broker.snapshot`: reject (`Busy` / 503) while `b.flushing.is_some()` or
       `!b.dlq_flights.is_empty()` or `b.state_sync_flight.is_some()`; close `sfd` if opening
       `dst` fails in `copy_tree` (`manage.blood:446-447`); write into a unique `.tmp` directory
       and atomically rename on completion (cleaning up `.tmp` on failure); move the file copy
       onto a background worker thread (or hardlink sealed segments + copy active files) so
       multi-GB snapshots do not trip client heartbeat timeouts.
     - `Broker.redrive`: call `write_pending()` every N messages (e.g. every 1 MiB / 1000
       records) so large DLQs cannot OOM `Log.tail`.
   - **Tests:** Add tests in `broker/core_tests.blood` and `broker/failure_tests.blood` for
     `replay` on `state.sync` failure, atomic `snapshot` cleanup on error, and large `redrive`.

4. **Harden `State.append` and `State.checkpoint` against I/O errors and poll stalls**
   - **Files:** `broker/subs/state.blood:338, 371-375, 420-464`; `broker/core/settle.blood:663-676`.
   - **Fixes:**
     - In `State.append`, advance `st.seq` only after `write_at` succeeds.
     - In `State.checkpoint`, if `truncate_fd` fails after `rename(tmp, snap)` succeeds, back
       off checkpoint retries (e.g. exponential backoff or flag `needs_truncate`) instead of
       re-writing and re-fsyncing `state.snap` on every settle.
     - Offload `state.snap.tmp` write + fsync to `aux_worker` so the main poll loop never
       blocks on 3 synchronous fsyncs.
   - **Tests:** Add `SimDisk` fault tests in `broker/subs/state_tests.blood` for failed
     `write_at` in `State.append` and failed `truncate_fd` after `rename` in `State.checkpoint`.

5. **Fix graceful shutdown, open/close cleanup, and minor storage/startup guards**
   - **Files:** `broker/server.blood:729, 1283-1361, 1420-1450`; `broker/core/open.blood:180-199,
     266-291`; `broker/core/declare.blood:64-85`; `broker/store/log.blood:441-455, 538-558,
     765-772`.
   - **Fixes:**
     - In `drain_and_stop`, reject new `PUBLISH` frames with `ShuttingDown` so in-flight
       publishes drain promptly instead of burning the full 5 s `SHUTDOWN_NS` timeout.
     - After `take_flushes` at `server.blood:1422`, run `to_sessions` and one final non-blocking
       flush pass before `close_all` so last-moment `CONFIRM` frames reach clients.
     - In `close_all`, use `transport_close` for peer links (preventing TLS double-close at
       line 1434) and close open `srv.admin` sockets cleanly.
     - Clamp `on_admin` remaining budget (`MAX_ADMIN_REQUEST + 1 - std.num.min(MAX_ADMIN_REQUEST,
       c.inbox.len())`) to eliminate `u64` underflow risk on oversized TLS records.
     - In `Broker.close`, append any remaining `sub.changes_view()` before `st.sync()`.
     - In `Broker.open`, close already-opened topic/sub descriptors if a later open step fails.
     - In `on_declare_subscription`, clean up `$dlq.*`/`$redrive.*` if subscription creation
       fails partway.
     - In `Log.drop_first`, handle `Fs.remove` failure cleanly before dropping the segment from
       accounting (or decrement `log.bytes` consistently and log an error).
     - Restore `segments[last].last_ts` on `Log.rollback` / `write_pending` failure.
     - Bound `recall_ids` startup memory in `Broker.open` to `dedup_max` across partitions
       instead of collecting `partitions × dedup_max` entries before slicing.
   - **Tests:** Add tests in `broker/core_tests.blood` and `broker/store/log_tests.blood` for
     `Broker.close` flushing pending sub changes, `Log.rollback` restoring `last_ts`, and
     bounded `recall_ids`.

**Gate:**
```sh
ARTERIA_TEST_FULL=1 blood test
blood check && blood lint && blood build arteria.main
```

---

## Phase 2: Blood client reliability (`client/blood/`)

Ensure the Blood client never hangs on dead sockets, never leaks fds on TLS reconnects, and
backs off cleanly against a single node.

1. **Add heartbeat / silence watchdog and write timeouts to `Conn`**
   - **Files:** `client/blood/conn.blood:446-463, 511-592, 620-637, 730-733`.
   - **Bug:** `Conn.request`, `Conn.publish_window`, and `Conn.next_delivery(.None)` call
     `read_frame(..., .None)` with no silence deadline and no client-side `PING`; `write_frame`
     has no write timeout (`std.u64.MAX` for TLS, blocking `send` for plain TCP). A half-open
     socket hangs the caller indefinitely.
   - **Fix:**
     - Derive a silence watchdog from `conn.session.heartbeat_ms` (e.g. `3 × heartbeat_ms`,
       falling back to a configurable read timeout if `heartbeat_ms == 0`), sending a client
       `PING` after `heartbeat_ms` of idle time in `next_delivery` and closing/failing the
       connection if no frame arrives within the watchdog window.
     - Enforce a bounded write deadline (`config.write_timeout_ms`, default e.g. `10_000`) on
       both TLS and plain TCP `write_frame`.

2. **Fix `Poller` fd leak on TLS handshake failure**
   - **File:** `client/blood/conn.blood:254-273`.
   - **Fix:** Close `poll` (`std.sys.Poll.close(mut poll)`) on `run_tls_handshake` error before
     propagating the failure.

3. **Fix partial-frame timeout reset in non-TLS `read_frame`**
   - **File:** `client/blood/conn.blood:579`.
   - **Fix:** Pass `deadline_left(deadline)` to `wait_readable` instead of the full original
     `timeout_ns`.

4. **Prevent 0 ms single-node reconnect storms and add backoff jitter**
   - **File:** `client/blood/client.blood:90-119`.
   - **Bug:** `after_transport_error` resets `retry_at_ns = 0` on `CLOSE(Busy)` /
     `CLOSE(ShuttingDown)`. With `nodes.len() == 1`, `next_delivery` reconnects in a tight
     0 ms loop against a busy/stopping broker.
   - **Fix:** Only reset `retry_at_ns = 0` when `c.nodes.len() > 1` (rotating to another peer);
     for `c.nodes.len() == 1`, use `note_failure`. Add jitter (e.g. ±25% or full jitter) to
     exponential backoff in `note_failure`.

5. **Enforce `max_frame` batching in `publish_window` and cap `conn.errors`**
   - **File:** `client/blood/conn.blood:605, 679, 717-726, 757`.
   - **Fix:** Split `publish_window` batches by encoded byte size against
     `conn.session.max_frame` in addition to `max_batch` count (rejecting any single message
     that exceeds `max_frame` before transmitting). Cap `conn.errors` deque (e.g. 1024 entries,
     dropping oldest) so callers that never drain `take_error()` cannot leak memory.

**Tests:** Add offline loopback / scripted-socket tests in `client/blood/client_tests.blood`
covering blackholed socket watchdog timeout, trickle-read deadline expiry, TLS handshake
failure fd cleanup, single-node `CLOSE(Busy)` backoff, and oversized `publish_window`
splitting.

**Gate:**
```sh
blood test client/blood/client_tests.blood
blood check && blood lint
```

---

## Phase 3: .NET F# & C# clients and Wolverine transports parity (`client/dotnet/`)

Keep `Arteria.Client` (F#), `Arteria.Client.CSharp` (C#), `Arteria.Wolverine` (F#), and
`Arteria.Wolverine.CSharp` (C#) in lockstep on every item below.

1. **Bind delivery settlement (`ACK`/`NACK`/`EXTEND`) to the originating `Connection`**
   - **Files:** `client/dotnet/Arteria.Client/Client.fs:415-452`;
     `client/dotnet/Arteria.Client.CSharp/Client.cs:453-504`;
     `client/dotnet/Arteria.Wolverine/Transport.fs:318-392`;
     `client/dotnet/Arteria.Wolverine.CSharp/Transport.cs:270-356`.
   - **Bug:** `Broker.open` resets `next_tag = 1` on single-node restart. When a slow handler
     from Connection #1 finishes after reconnect, `AckAsync(tag)` sends Connection #1's tag on
     Connection #2, silently ACKing a *different* in-flight delivery with the same tag.
   - **Fix:** Associate each delivery (and `ArteriaEnvelope`) with the `Connection` instance
     (or monotonic connection epoch) that delivered it. Route `SubscribeAsync` and Wolverine
     `Ack`/`Nack`/`Extend` to that specific `Connection`, turning stale-connection settlements
     into a safe no-op (or `DeliveryExpired`/ignored) rather than forwarding onto a new
     connection.

2. **Fix `Connection.SendRequest` close race, write timeouts, zero-heartbeat, and `WELCOME` framing**
   - **Files:** `client/dotnet/Arteria.Client/Connection.fs:87-106, 177-210, 276-288`;
     `client/dotnet/Arteria.Client.CSharp/Connection.cs:138-168, 258-290, 407-425`.
   - **Fixes:**
     - Re-check `closed.Task.IsCompleted` *after* inserting `tcs` into `pending`; if closed,
       remove `corr` and fault `tcs` immediately (eliminates the `Fail()` race hang).
     - Pass a linked `stop.Token` + bounded write timeout (`WriteTimeout`, default e.g. 10 s)
       to `writeLock.WaitAsync(...)` and `stream.WriteAsync(...)`, failing the connection on
       write timeout so a blackholed socket never stalls `Pong` replies.
     - Guard `ReadLoop` timeout when `session.heartbeat <= TimeSpan.Zero` (do not call
       `CancelAfter(TimeSpan.Zero)`).
     - Preserve any bytes read past the `WELCOME` frame in `ConnectAsync` (`buf[n..count]`) and
       seed `ReadLoop` with them instead of discarding them.

3. **Un-poison `declares` when the broker refuses a declaration**
   - **Files:** `client/dotnet/Arteria.Client/Client.fs:284-289`;
     `client/dotnet/Arteria.Client.CSharp/Client.cs:324-334`.
   - **Fix:** Remove the entry from `declares` if `Request(body)` fails with a non-retryable
     broker `ArteriaException` (`Conflict`, `Denied`, `UnknownTopic`, `Invalid`) — matching
     Blood client behavior (`client/blood/client.blood:342`).

4. **Prevent 0 ms single-node post-`WELCOME` reconnect spin loops and add backoff jitter**
   - **Files:** `client/dotnet/Arteria.Client/Client.fs:125-171`;
     `client/dotnet/Arteria.Client.CSharp/Client.cs:93-149`.
   - **Fix:** Track connection uptime (e.g. only reset `failed = 0` after the connection stays
     healthy past a minimum threshold such as 5 s, or increment `failed` when a single-node
     connection drops immediately after `WELCOME`) and apply jitter to `Task.Delay(delay)`.

5. **Fix `PublishLoop` frame sizing, `DisposeAsync` hangs, locking, and semaphore lifecycle**
   - **Files:** `client/dotnet/Arteria.Client/Client.fs:119, 197-218, 265, 358-360, 454-475`;
     `client/dotnet/Arteria.Client.CSharp/Client.cs:89, 199-227, 299-309, 396-398, 507-536`.
   - **Fixes:**
     - Split `PublishLoop` batches by encoded byte size against `c.Session.MaxFrame` (in
       addition to `MaxBatch`), failing oversized single messages immediately with a clear
       exception instead of breaking the connection.
     - In `DisposeAsync`, drain `queue` and cancel/fault all remaining `PendingPublish.Reply`
       TCSs (matching `ackQueue`), and cancel `firstConnect`.
     - Use a dedicated `private readonly object _startLock = new()` in `Client.cs` instead of
       `lock (_loops)` while mutating `_loops`, and synchronize `loops` initialization in
       `Client.fs`.
     - Tie the publish `SemaphoreSlim` (in-flight window) to each `Connection` instance (or
       dispose safely once unused) so reconnects cannot leak semaphores or allow old permits to
       overshoot `MaxInflight` on the new connection.

6. **Harden Wolverine `ArteriaListener` error handling**
   - **Files:** `client/dotnet/Arteria.Wolverine/Transport.fs:349-355`;
     `client/dotnet/Arteria.Wolverine.CSharp/Transport.cs:275-305`.
   - **Fix:** When `TransformDelivery` or `ReceivedAsync` throws an unexpected exception,
     best-effort `NackAsync` on the delivery's originating connection (wrapped in `try/catch`
     so disconnect errors never become unobserved task exceptions). Wrap `AckAsync`/`NackAsync`
     in the `DeliveryAckException` / `DeliveryRetryException` / `DeliveryDeadLetterException`
     catch blocks in C# the same way.

**Tests:** Add NUnit tests in both F# (`Arteria.Client.Tests`, `Arteria.Wolverine.Tests`) and
C# (`Arteria.Client.CSharp.Tests`, `Arteria.Wolverine.CSharp.Tests`) using local mock TCP
servers covering:
- cross-restart tag aliasing (old tag `1` ignored after reconnect),
- `SendRequest` racing with `Fail`,
- write timeout on stalled socket,
- trailing bytes in `WELCOME` packet,
- refused `DeclareTopic` not replayed on reconnect,
- `PublishLoop` splitting batches at `MaxFrame`,
- `DisposeAsync` unblocking queued `PublishAsync` callers,
- Wolverine listener NACKing on `TransformDelivery` exception.

**Gate:**
```sh
(cd client/dotnet && dotnet test)
```

---

## Final Verification Gate

Run all checks together after all phases land:

```sh
blood check
blood lint
ARTERIA_TEST_FULL=1 blood test
blood build arteria.main
(cd client/dotnet && dotnet test)
```
