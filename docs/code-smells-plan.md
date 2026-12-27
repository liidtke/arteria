# Arteria code-smell and readability plan

Companion to `docs/high-priority-plan.md`. This plan covers **small, behavior-preserving
cleanups** for readability, maintenance and contributor speed, not the performance/durability
fixes already listed there.

Scope note: the working tree currently contains in-progress changes from the high-priority plan
(cluster phase 5, fsync rollback, duplicate-topic handling, etc.). Do the non-overlapping items
first or wait for those changes to land and rebase this work on top of them. Avoid mixing
cleanup with behavior changes in the same change where practical.

Current baseline from the repository tools:

- `blood lint` reports 6 advice items (1 `indexed_for_mut`, 5 `silent_try_discard`).
- `blood lint --dead --entry arteria.main` reports 4 dead definitions and 8 definitions used
  only by tests.

Progress:

- **TUI cleanup started and the file split is done:** `broker/tui.blood` is now
  `broker/tui/{model,console,paint,keys,run}.blood`, with the TUI dead helpers removed, the
  four fetch helpers collapsed into `fetch_json<T: std.Json>`, one `AdminAuth` per refresh,
  shared rate calculation, and a dedicated `TuiError`.
- Verified: `blood test broker/tui_tests.blood`, `blood lint broker/tui` (0 findings),
  `blood build arteria.main`. `blood check` is temporarily blocked by an unrelated
  in-progress failure in `broker/session_tests.blood:240`.
- Remaining in the TUI/CLI area: move `AdminAuth`/`admin_exchange`/JSON decoding and shared
  formatting into a shared CLI/admin-client module (1.2), then the namespace/package split
  noted in Phase 4.

### Status (2026-12-27, fourth pass)

`blood lint` reports 0 findings; `blood lint --dead --entry arteria.main` reports no dead code and
4 deliberate test hooks (`router_audit`, `Sub.audit`, `segment_count`, `name_streams`), each
labeled `Test hook:` in its doc comment. All tests pass (145).

| Item | Status |
| --- | --- |
| Phase 0 lints and dead code | Done. `Broker.topic_names` and the unused `node_cfg` test helper removed; router tests read `Router.info` instead of the four `count_*`/`link_is_up` hooks, which are gone. |
| 1.1 `fsio` wrappers | Partly. The pass-through `close_fd` wrappers are gone. The others stay: they are the mapping from `std.sys.IoError` to each module's error type, which Blood does not do implicitly; each section says so. |
| 1.2 shared admin client | Done. `broker/admin_client.blood` holds `CliError` (was `CtlError`), `AdminAuth`, `admin_exchange`, `admin_ok`, `expect_ok`, `decode_json`, `pad` and `duration`; `ctl` and `tui` use them, and `tui`'s `age_text` is replaced by `duration`. |
| 1.3 log events and broker topic names | Done. `LogEvent.info/warn/error` replace every hand-written level; `note` and the router's `log` take an event. `is_internal_topic`, `dlq_name`, `redrive_name` and `dlq_subscription` live in `topology.blood` and replace the `"$$..."` literals in core, ctl and tui. |
| 1.4 timing constants | Done. `ms_to_ns` replaces the local `ms` copies; `JOURNAL_SYNC_MS`, `RETENTION_EVERY_MS`, `MAX_ADMIN_CONNS`, `CLOSE_FLUSH_NS` and `STOP_POLL_NS` name the remaining literals. |
| 2.1 broker/router helpers | Done. `publish_reply` is the one place for the `corr == 0` rule, with a test; both use `Config.token` and `Token.publish_refusal`. Declare validation is not duplicated: the router forwards declares and each node's broker checks them. |
| 2.2 long functions | Partly. `Config.parse` is split into `parse_top`/`parse_limits`/`parse_defaults`/`parse_topic` and takes defaults from `Config {}`, with a test that `deploy/arteria.toml` holds exactly the defaults; `serve` shares `listen_raw`; `Router.link_down` is `drop_calls`/`mark_lost_tags`/`reset_windows`; `Broker.metrics` uses one `series` helper; `Router.tick` is `late_nodes`/`expire_tags`, `rebalance` is `cut_to_credit`/`grant_free` plus the reclaim step (an over-grant planted in `grant_free` fails 9 router tests). `Router.handle` and `admin.api` stay: each is one flat dispatch. |
| 2.3 TUI split | Done (first pass). |
| 2.4 socket helpers | Partly. One `write_out` loop serves sessions, admin connections and links. |
| 3.1 topology strings | Done. `mode_of_name`/`backoff_of_name` parse strictly for the config and `Topology.load`, which refuses unknown values (test in `failure_tests.blood`). |
| 3.2 sentinels | Done for the internal ones. Link failures are `Option<str>`; `record_failure` takes a `NextTry` (`Later(Option<u64>)` or `Dead`) instead of a flag and a `0` delay, converted once from the wire in `retry_of`. The `0` defaults in declares and `Retry` are wire and config meaning, resolved once in `resolve_topic` and `Policy.of`. |
| 3.3 newtypes | Not started: the plan makes it optional, and the bit layouts already have doc comments. |
| Phase 4 | Done, apart from local renames outside the functions touched. 4.1: `ctl` and the admin client are namespace `arteria.cli` (tests in `broker/ctl_tests.blood`) and the TUI is `arteria.dashboard`; the TUI reaches the CLI only through `arteria.cli`'s public items, and helpers only `ctl` uses are private (`ctl_request`, the table and merge functions, `NodeAnswer`, `admin_exchange`, `expect_ok`, `pad`, `cli_err`), as are the TUI's argument parsing and runner. 4.2: `serve_err` builds `ServeError`; the TUI's fetch fails with `CliError` instead of returning a bare `str`. 4.3: long locals renamed in `commit`, `bury` and `Broker.redrive`; `b`/`si`/`ti` stay as the codebase's convention for broker and indices. 4.4: `Session` fields and most `Link` fields are private. 4.5: every exported item in `broker/` has a doc comment. 4.6: no stale status markers found in code comments. |
| Phase 5 | Partly. Named seed and fault-sweep counts in `router_tests.blood` and `failure_tests.blood`; tests for the shared admin client, broker topic names and the example config. |

---

## Goals

1. Make the existing lints and dead-code report clean, with deliberate exceptions documented.
2. Remove duplicated low-level code and duplicated protocol/CLI logic before it diverges.
3. Split long, multi-purpose functions and the monolithic TUI/CLI surface into named pieces.
4. Replace stringly typed internal state and magic sentinels where an `Option`/enum or named
   constant makes intent clearer.
5. Improve names, module boundaries and visibility in the functions touched anyway.
6. Keep every step reviewable and behavior-preserving, with tests and `blood check`/`blood lint`
   passing after each step.

### Non-goals

- Do not rework the versioned wire, record or state formats as part of cleanup.
- Do not merge intentionally separate codecs (`wire` frame codec vs store record codec vs state
  journal codec); they evolve independently.
- Do not do a mechanical rename across the whole repo in one commit.
- Do not hide correctness/performance work inside "cleanup" commits (keep those in the
  high-priority plan).

---

## Phase 0 — Make the linters clean (quick wins)

These are small and can land first once the current working-tree changes are settled.

| Area | Smell | Action |
| --- | --- | --- |
| `broker/topology.blood` (`Topology.load`) | `indexed_for_mut`: mutates `t.subscriptions[i]` element by element | Replace with `for sub in mut t.subscriptions { sub.topics = distinct_topics(sub.topics) }` (or the syntax accepted by Blood 0.0.23) and keep the existing test coverage. |
| `broker/core.blood` (`drop_last_topic`) | Three `silent_try_discard` warnings: ignored `try` results | Make the cleanup helper explicit: either propagate/catch and log each cleanup failure through the broker event log, or collect failures and emit one error event. No silent `let _ = try ...` on cleanup paths. |
| `broker/core.blood` (`on_declare_topic`, `on_declare_subscription`) | `silent_try_discard` around topology cleanup/save handling | Handle the expected failure in a named `catch` or log it; keep the returned protocol error unambiguous. Add/adjust a failure-path test if the behavior changes. |
| `broker/manage.blood` (`Broker.redrive`) | `silent_try_discard` around a cleanup/result path | Replace the discarded `try` with an explicit result and error event/answer so a failed cleanup is visible to the caller. |
| Dead definitions | `Broker.topic_names` (`core.blood`), `put_left` and `paint_num` (`tui.blood`) have no live caller | Delete unused helpers, or if they are intended as future API, document and test them; default is delete. **Done for TUI:** `put_left`, `paint_num` and unused `Palette.purple` removed. `Broker.topic_names` still pending. |
| Test-only production helpers | `Router` `link_is_up`/`count_forwarded`/`count_fallbacks`/`count_conflicts`, `Log.segment_count`, `State.name_streams`, `Sub.audit`, `router_audit` | Prefer public observation (`Router.info`, snapshots, existing accessors) from tests where possible; otherwise group deliberate test hooks under a clearly marked "test hooks" section with comments. Do not expose new production API just for tests. |

Gate: `blood lint` has no advice output and `blood lint --dead --entry arteria.main` has no
unexplained entries. Keep the two lint commands in the finish checklist so these do not return.

---

## Phase 1 — Remove duplicated low-level and cross-command code

### 1.1 Consolidate raw file helpers in `arteria.fsio`

- `broker/store/log.blood` and `broker/subs/state.blood` each define local wrappers for
  `write_at`, `sync_fd`, `truncate_fd`, `close_fd`, `sync_dir`, and an `io` adapter.
- `broker/fsio.blood` already owns raw-descriptor helpers.
- Change: make both modules call `arteria.fsio` directly and keep only their module-specific
  error mapping (e.g. `io(e) -> Error` / `StateError`) and format-specific encode/decode
  functions.
- Keep `wire/frame.blood`, `store/record.blood`, and `subs/state.blood` encodings separate but
  standardize their helper names/signatures (`put_u*`/`put_str`, `get_u*`/`get_str`) and error
  wording.
- Check: storage and state crash/reopen tests unchanged; `blood lint` clean.

### 1.2 One shared admin/CLI client layer

Currently `ctl.blood`, `tui.blood` and `ctl` command execution overlap:

- `ctl` owns `AdminAuth`, `admin_exchange`, `parse_ctl`, `run_ctl`.
- `tui` imports `CtlError` and calls `admin_exchange`, `parse_ctl`, `run_ctl`.
- four copies of the same HTTP-status + JSON-decode pattern were in `fetch_topics`/`fetch_subs`/
  `fetch_clients`/`fetch_logs`; **done:** collapsed into one generic `fetch_json<T: std.Json>`
  in `broker/tui/model.blood`.
- **done:** `App.refresh` builds one `AdminAuth` instead of four.
- **done:** `parse_tui_args` now fails with `TuiError`, not `CtlError`.
- remaining: `AdminAuth`/`admin_exchange` and shared formatting still need to move out of
  `ctl.blood` into the shared module; TUI still catches `CtlError` for `admin_exchange` and
  console command execution.
- CLI tables and JSON decoding are repeated across `status_table`, `cluster_status_table`,
  `cluster_logs`, `ask_node`, `run_one`.

Change:

1. Create a small shared CLI/admin-client module (file first, package split later) holding:
   - `AdminAuth` / admin request-and-response helper returning a typed result;
   - `get_json<T: std.Json>` / `decode_json<T: std.Json>` with one `FetchError`/`CliError`
     type instead of bare `str` errors and repeated `try ... catch { std.json.Bad => ... }`;
   - shared status/body helpers (`expect_200`).
2. Let `ctl` and `tui` call that module; `tui` gets its own `TuiError` (or shared `CliError`)
   rather than borrowing `CtlError`.
3. Extract common formatting helpers used by both: `pad`, duration/human-time formatting (`ctl`
   `duration` vs `tui` `age_text`), table-row rendering, and byte/number formatting where
   identical.
4. Add unit tests for shared formatting/decoding; keep existing `ctl`/`tui` tests as regression
   coverage.

### 1.3 Shared log-event helpers and internal-name helpers

- Many modules build raw `LogEvent { level: "info"|"warn"|"error", msg, fields }` literals
  (`core`, `server`, `router`, `manage`, `log`). Add constructors such as
  `LogEvent.info(msg, fields)`, `.warn`, `.error` (or `LogEvent.new`) and use them so levels are
  not hand-written strings.
- Internal topic names/prefix checks are scattered as string literals (`"$$dlq."`, `"$$redrive."`,
  `starts_with("$$")`). Define named helpers/constants in one place:
  - `is_internal_topic_name(name)`
  - `dlq_topic_name(subscription)` / `redrive_topic_name(subscription)`
  - use them from core, admin, ctl and tui instead of re-deriving `$dlq`/`$redrive` names.
- Keep the colon-free, newline-free naming invariants documented where the names are built.

### 1.4 Centralize timing and tuning constants

- `server.blood`, `session.blood`, `cluster/link.blood`, `subs/policy.blood` all contain local
  `ms(n)` conversions or repeated `1_000_000`.
- Named constants live in some places (`LOG_HISTORY`, `TAG_BITS`, `FRESH_MS`, `HISTORY`) but
  magic values remain scattered: admin connection cap `64`, journal sync `200`, retention `10_000`,
  dedup defaults, table widths, HTTP status numbers in `manage`/`admin`.
- Change: group timing/limit constants per module at the top with a short comment and unit
  suffix (`_MS`, `_NS`, `_BYTES`). Use one `ms_to_ns`/`secs_to_ms` helper rather than local
  copies. Keep config-driven limits in `Config`; only put internal constants in code.

---

## Phase 2 — Reduce structural duplication and split long units

### 2.1 Share broker/router protocol helpers

`broker/core.blood` and `broker/cluster/router.blood` both implement:

- token lookup and `can_publish` / `can_consume` / `can_declare` checks;
- `accept`/`deny`/reply-to-client helpers;
- publish outcome handling, including the `corr == 0` success/error response branch;
- declare validation and `SubSpec`/`TopicSpec` construction;
- `Out` construction and error-code mapping.

Change in incremental steps:

1. Introduce one borrowed token lookup (`token_view(cfg, index)`) and use it in both paths.
2. Extract a `publish_reply` helper that formats a publish result identically for `commit` and
   `finish_publish`; make it the single place for `corr == 0` behavior.
3. Extract shared `OK`/`ERROR` reply constructors and declare-field validation so core and
   router do not drift.
4. Keep router socket-free and preserve its tests; add a small test asserting the shared
   outcome/error mapping agrees for `corr != 0` and `corr == 0`.

### 2.2 Split long functions along existing comments

Functions that currently mix several phases and locals should be split into named helpers
without changing behavior:

- `broker/config.blood` `Config.parse`: extract `parse_listen`, `parse_limits`,
  `parse_defaults`, `parse_topics`, `parse_subscriptions`; start from `Config {}` defaults or
  named default constants instead of duplicating default literals inside parser branches. Add a
  test that `Config.parse("")` matches the struct defaults (and that documented defaults in
  `deploy/arteria.toml` stay aligned).
- `broker/server.blood` `serve`: extract listener/admin setup, poll/signal setup and a single
  cleanup helper; remove duplicated close paths in error branches.
- `broker/core.blood` `Broker.open`, `open_sub`, `settle`: extract named setup/refresh helpers
  (internal-topic ensure, state restore, stream end refresh, delivery/bury/journal/retain
  phases) so orchestration reads as a short pipeline.
- `broker/cluster/router.blood` `link_down`, `tick`, `rebalance`, `handle`: extract the phases
  already described in their comments (`detach_calls`, `mark_lost_tags`, `reset_windows`, etc.).
- `broker/manage.blood` `Broker.metrics`: factor repeated gauge/counter blocks and label
  escaping into helpers; `Broker.redrive` and `copy_tree` can get small copy/stream helpers.
- `broker/admin.blood` `api`: use a clear route dispatch helper/table and status constants
  instead of repeated string comparisons with numeric statuses.
- `broker/ctl.blood` `run_ctl` / `ask_node` / `run_one`: share request/decode/status handling
  after Phase 1.2.

### 2.3 Split `broker/tui.blood` by responsibility — **DONE for file split**

`tui.blood` is ~1,400 lines covering data fetching, model/rate history, console, layout,
palette, six panel painters, key handling and runtime. Split into files/modules (and later a
separate package as described in the build-speed plan):

- [x] `tui/model.blood`: `App`, row types, history/rates, refresh/update state;
- [x] `tui/console.blood`: console line buffer, line wrapping, word splitting, console history
  and `execute_console` (the command parser can reuse shared CLI parsing);
- [x] `tui/paint.blood`: palette, grid/text helpers, charts, panels;
- [x] `tui/keys.blood`: key decoding/navigation/handlers;
- [x] `tui/run.blood`: arguments and runtime loop;
- [x] removed `broker/tui.blood` after the split;
- [x] removed dead TUI helpers (`put_left`, `paint_num`) and unused `Palette.purple`;
- [x] removed unused `now_ns` parameter from `step_events`;
- [x] collapsed the four `fetch_*` duplicates into generic `fetch_json<T: std.Json>`;
- [x] extracted `sample_rate` for the duplicated topic/subscription/global rate logic;
- [x] replaced repeated `AdminAuth` construction in `App.refresh` with one local value;
- [x] added `TuiError` for `parse_tui_args` and updated the TUI tests;
- [ ] move shared `AdminAuth`/admin client and formatting helpers out of `ctl.blood` (tracked
  in 1.2);
- [ ] namespace/package isolation of the TUI (Phase 4 / build-speed plan).

Verification for this step: `blood test broker/tui_tests.blood` passed, `blood lint broker/tui`
reported 0 findings, and `blood build arteria.main` succeeded.

### 2.4 Unify socket buffering helpers in `server.blood`

`Session`, `AdminConn` and cluster `Link` all own inbox/outbox `Bytes` and repeat read/write
loops (`read_some`, `write_some`, `flush`/`flush_link`, `Step`, interest selection). Introduce
a small `lib`/`conn_io` helper for:

- reading up to `READ_CHUNK` with `WouldBlock`/`EINTR` handling;
- flushing an outbox from an offset until blocked/empty and returning the final state;
- computing `Readable` vs `Writable` interest.

Keep protocol state (`Session`, `AdminConn`, `Link`) separate; this only removes duplicated
socket boilerplate and makes the subtle partial-write behavior live in one place.

---

## Phase 3 — Replace stringly typed state and ambiguous sentinels

### 3.1 Validate topology strings instead of silently defaulting

- `SubSpec.mode` and `SubSpec.backoff` are strings; `mode_of`/`policy` currently treat any
  unknown string as `Shared`/`Exponential`.
- Change: add strict parse helpers for mode/backoff, use them in `Config.parse` and
  `Topology.load`, and report `Malformed`/`ConfigError` on unknown values. Reuse the same
  helpers in `SubSpec.of` and `SubSpec.policy`.
- Add tests that corrupted/unknown `topology.json` values are refused rather than silently
  treated as defaults.

### 3.2 Replace empty-string sentinels with `Option` / small enums

- `LinkInput.failure: str = ""`, `Link.broken: str = ""`, and `Link.tick -> str` where `""`
  means no failure.
- `record_failure(..., dead: bool, delay_ms: u32, ...)` uses boolean mode and `0` meaning the
  policy default.
- Change these to `Option<str>` (or a tiny `LinkFailure`/`RetryAction` enum) and `Option<u32>`
  where the value is genuinely optional. Protocol integers may still use `0` as "default" on
  the wire, but convert to `Option`/resolved values at the boundary and document it once.
- Review `0` sentinels for `max_bytes`, `max_age_ms`, `partitions`, `lease_ms`, `delay_ms`,
  `sync_interval_ms`, `dedup_*`: keep the wire/config meaning documented in one place and avoid
  re-checking raw `0` in several layers.

### 3.3 Optional ID/newtype cleanup (later, only if it improves clarity)

Connection ids, delivery tags, consumer ids, subscription/topic indices and node indices are all
`u64`/`u32` and move through many signatures (`conn: u64`, `tag: u64`, `token: u64`,
`node: u64`). This causes easy argument-order mistakes in core/router/server. If Blood supports
ergonomic zero-cost wrappers here, introduce small newtypes (`ConnId`, `Tag`, `TopicIndex`,
`NodeIndex`) in a focused follow-up, not as part of mechanical cleanup; otherwise keep the
current naming convention and add doc comments on the bit-encoding helpers (`peer_consumer`,
`consumer_conn`, `peer_cid`, `TAG_BITS`).

---

## Phase 4 — Naming, visibility and comments

1. **Module/namespace boundaries.** `broker/core`, `server`, `admin`, `manage`, `ctl`, `tui`,
   `log` and `main` all use `namespace arteria`, and `tui` reaches into `ctl` internals. Split
   CLI/admin concerns into explicit namespaces/modules (or packages in the build-speed plan) so
   dependencies are visible and private helpers cannot be called accidentally across features.
2. **Consistent error types and constructors.** Keep `ConfigError`, `AdminError`, `CtlError`,
   `ServeError` and `OpenError` only where callers distinguish them; give each a small set of
   constructors/status helpers. Avoid bare `str` errors (`TUI` fetch helpers) and stringly
   `fail` messages for conditions callers must branch on.
3. **Local variable names in long functions.** In touched functions replace cryptic locals
   (`b`, `ti`, `si`, `st`, `e`, `p`, `c`, `tr`, `w` in long bodies) with descriptive names;
   retain conventional short loop indices inside tight 2–5 line loops. Do not mass-rename tests
   or unrelated files.
4. **Visibility.** Review `pub` fields in `Session`/`Link` and helper exports used only across
   same-package files; expose the smallest surface needed by tests and callers. Remove public
   test-only helpers in favour of existing snapshots/info accessors.
5. **Doc comments and units.** Ensure every exported `pub` item has a `///` line saying what it
   does and its time unit when relevant (`_ms`/`_ns`); document invariants next to the type
   fields that encode them (lease deadlines, synced offsets, tag bit layout, compacted floors).
   Existing comments are already good; fill gaps introduced by extracted helpers.
6. **Comment stale markers.** When touching docs/comments, keep status notes honest (remove
   stale "not implemented"/"not done" comments in code if the behavior changed); do not mix doc
   history rewrites into code cleanup unless needed.

---

## Phase 5 — Tests and guardrails

- Add a small shared test-fixture helper within test files for repeated broker/topic/message/
  sim setup where duplication is high; do not export test fixtures from production modules.
- Replace magic seed/trial counts in tests with named constants (`DEFAULT_SEED_COUNT`,
  `PROPERTY_TRIALS`, etc.) so expensive matrices are easy to tune in one place.
- Add regression tests for cleanup-sensitive behavior:
  - `Config.parse("")` equals `Config {}` defaults.
  - Unknown topology mode/backoff is rejected.
  - Shared CLI admin client returns consistent status/JSON errors for `ctl` and `tui`.
  - Existing storage/state/router tests continue to pass unchanged.
- Keep the finish gate for every cleanup change: `blood test` for touched targets,
  `blood check`, `blood lint`, and `blood lint --dead --entry arteria.main`; `blood build
  arteria.main` once the full sequence lands.

---

## Suggested commit / work sequence

1. **Lint and dead code:** fix 6 lint advices, remove 4 dead functions, decide test-hook policy.
2. **Shared helpers:** `fsio` wrappers, log event constructors, internal-name helpers, time
   constants, shared admin client + formatting.
3. **Split long units:** config parser, server `serve`, core open/settle, router phases, admin
   dispatch, manage metrics/redrive/copy.
4. **[x] Split TUI:** model/console/paint/keys/run files, then collapse repeated fetch/update code
   (file split and TUI-local deduplication done; shared CLI admin client remains in step 2).
5. **Stringly state cleanup:** topology validation, `Option`/enum replacements, named defaults.
6. **Boundaries and naming:** namespace/visibility pass, error constructors, local names in
   touched functions, doc comments/unit checks.
7. **Tests/guardrails:** shared test helpers and named test constants, lint/dead checks in the
   routine verification.

Each step should be its own reviewable change with no behavior changes unless explicitly called
out and tested.
