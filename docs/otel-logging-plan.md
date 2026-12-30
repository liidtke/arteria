# Plan: OpenTelemetry-compatible logging

Status: done (phases 1-4; phase 5 optional/deferred)
Date: 2026-12-26
Scope: make Arteria's structured logs carry the OpenTelemetry log data model (severity, resource, scope, attributes, trace/span correlation) and gain an optional OTLP export path. Datadog and Elastic APM ingest OTLP logs, so one generic exporter is enough; no vendor-specific code in the broker.

## 1. Goal and non-goals

**Goal.** Every broker log event is one structured record with a stable event name, typed attributes, OpenTelemetry severity, resource and scope metadata, and optional trace context. Existing outputs keep working (`logfmt` on stderr, `/api/logs`, `arteria ctl logs`, `arteria tui`), and the same record can be rendered as logfmt, JSON or OTLP without changing call sites.

**Why now.** The current `LogEvent { level, msg, fields: Vec<(str, str)> }` is a good base, but `msg` is prose, keys are short ad-hoc names, records have no resource or trace context, and the only sinks are synchronous stderr and a 2,000-entry ring of preformatted lines. Moving to OTel-compatible records later would touch every emitter, the admin API and the TUI; doing the schema first makes export and correlation additive.

**Non-goals.**

- Full distributed tracing. `pkg/otel` can supply trace IDs and W3C propagation; span export and broker spans are a separate effort.
- OTLP metrics. Prometheus `/metrics` stays; move or mirror metrics later if needed.
- A vendor SDK or Datadog/Elastic-specific payloads.
- On-disk log spooling or durable delivery of logs. Logs are best-effort telemetry; the collector owns durable buffering, sampling and routing.
- Changing the wire protocol. Message headers already accept arbitrary `traceparent` values; HELLO/declare trace context would be a protocol change (`docs/protocol.md`, `wire/`, `client/dotnet/Arteria.Client/Wire.fs`, `client/dotnet/Arteria.Client.CSharp/Wire.cs`, `testdata/frames/`) and is deferred.

## 2. Current state

| Piece | Where | Today |
| --- | --- | --- |
| Event model | `broker/core.blood` | `LogEvent { level, msg, fields }`, constructors `LogEvent.info/warn/error` |
| Formatting and stderr | `broker/log.blood` | `logfmt(ts, e)` -> `ts=... level=info msg="..." k=v`; `log_line` stamps RFC 3339 wall clock; `log_event` writes stderr synchronously |
| Emission | `broker/core.blood`, `broker/server.blood`, `broker/cluster/router.blood`, `broker/admin.blood`, `broker/manage.blood`, `broker/main.blood` | ~30 event kinds: connection open/close/refused, declare, dead-letter, expiry/retention, fsync/rollback/state failures, admin refusal, snapshot, cluster link/forward failures, listening/stopped |
| History | `Broker.push_log` in `broker/core.blood` | `LogEntry { seq, ts_ms, level, msg, line }`, at most 2,000 entries, trimmed to 1,000 when full |
| Readers | `broker/admin.blood` `/api/logs`, `broker/ctl.blood`, `broker/tui/` | Admin filters by `level` and `grep`, returns `LogEntry[]`; ctl prints raw `line`; TUI compacts `line` |
| Config | `broker/config.blood`, `deploy/arteria.toml` | No log settings at all |
| Blood packages available | `~/Projects/blood/pkg/otel`, `pkg/log`, `pkg/log/otlp` | `pkg/otel`: W3C `traceparent`/`tracestate`, IDs, sampling, spans, OTLP/HTTP **traces**. `pkg/log/otlp`: async-batched OTLP/HTTP Protobuf exporter for `std.Log` records (logs and traces), config from `OTEL_*` env, gzip, retry, redacted headers. Neither has OTLP **logs** in `pkg/otel`. |

Known operational gap (`docs/high-priority-plan.md`): `log_events` writes stderr synchronously on the poll loop, so a slow stderr consumer can stall sockets and timers. OTLP export must not add another blocking call to that loop.

## 3. Record model and OTel mapping

Extend `LogEvent` in `broker/core.blood` (it stays socket-free and testable):

```text
LogEvent {
    event: str,                 // stable machine name, e.g. "arteria.client.connected"
    level: str,                 // "debug" | "info" | "warn" | "error"
    msg: str,                   // human body, unchanged from today
    fields: Vec<(str, str)>,    // canonical attribute keys, string values for now
    trace_id: str = "",         // 32 lowercase hex chars, empty when unknown
    span_id: str = "",          // 16 lowercase hex chars, empty when unknown
    trace_flags: u8 = 0,
}
```

Constructors take `(event, msg, fields)`; `LogEvent.info("arteria.client.connected", "client connected", [...])`. Unknown/legacy code can derive an event name from msg only in tests; production call sites pass an explicit constant.

### 3.1 Severity

| Arteria level | OTel severity text | OTel severity number |
| --- | --- | --- |
| `debug` | `DEBUG` | 5 |
| `info` | `INFO` | 9 |
| `warn` | `WARN` | 13 |
| `error` | `ERROR` | 17 |

`severity_text` is upper-case in OTel/OTLP; the logfmt `level=` value stays lower-case (`info`, `warn`, `error`) so existing filters and `ctl logs --level` keep working. `debug` is accepted by config but no current event uses it; it is reserved for verbose diagnostics.

### 3.2 Resource and scope

Set once per process, identical for stderr JSON and OTLP:

| Attribute | Source |
| --- | --- |
| `service.name` | `log.service_name`, default `"arteria"`; `OTEL_SERVICE_NAME` overrides when set |
| `service.version` | Broker package version (`0.1.0`, embedded constant) |
| `service.instance.id` | Cluster node id when `[cluster]` is configured, else a random per-process id (`std.sys.Random`), so restarts are distinguishable |
| `deployment.environment.name` | `log.environment` or `OTEL_RESOURCE_ATTRIBUTES`, empty when unset |
| `arteria.node.id` | Cluster node id when clustered, omitted otherwise |
| `telemetry.sdk.name` / `.language` / `.version` | `blood` / `blood` / compiler or package version, on OTLP export |

Optional `OTEL_RESOURCE_ATTRIBUTES` adds/overrides resource attributes (comma-separated `key=value`), matching OTel conventions. Host name is not collected by default.

Scope: `name = "arteria"`, `version = service.version`.

### 3.3 Canonical attribute keys and stable event names

Use OTel-style dotted keys in the record itself, and render the same keys in logfmt and JSON. This changes current logfmt key names (`conn` -> `arteria.conn.id`, `topic` -> `arteria.topic.name`, ...); the default line format stays logfmt and the values/order stay stable. Mapping:

| Old key | Canonical attribute |
| --- | --- |
| `conn` | `arteria.conn.id` (u64 as decimal string, typed as int in OTLP) |
| `name` (client) | `arteria.client.name` |
| `token` | `arteria.token.name` |
| `topic` | `arteria.topic.name` |
| `partition` | `arteria.partition.index` |
| `subscription` | `arteria.subscription.name` |
| `node` | `arteria.node.id` |
| `partitions` | `arteria.topic.partitions` |
| `topic(s)` in declares | `arteria.subscription.topics` (comma-joined, same as today) |
| `mode` | `arteria.subscription.mode` |
| `count` | `arteria.count` |
| `reason` | `arteria.reason` |
| `attempts`, `offset`, `records`, `bytes`, `path`, `addr`, `admin`, `data_dir`, `timeout_ms`, `error`, `rollback_error` | `arteria.attempts`, `arteria.offset`, `arteria.records`, `arteria.bytes`, `arteria.path`, `arteria.addr`, `arteria.admin.addr`, `arteria.data_dir`, `arteria.timeout_ms`, `error.type` / `error.message`, `arteria.rollback_error` |
| `level` in admin refusals | `arteria.level` |

Stable event names (one per existing message; body text unchanged):

| Body (current) | `event` |
| --- | --- |
| `client connected` / `connection closed` / `client refused` | `arteria.client.connected` / `.closed` / `.refused` |
| `topic declared` / `subscription declared` | `arteria.topic.declared` / `arteria.subscription.declared` |
| `dead-lettered` | `arteria.message.dead_lettered` |
| `expired by max_age` | `arteria.message.expired` |
| `dead letters redriven` / `dead letters partly redriven` / `dead letters purged` | `arteria.dead_letters.redriven` / `.partly_redriven` / `.purged` |
| `snapshot written` | `arteria.snapshot.written` |
| `admin request refused` | `arteria.admin.refused` |
| `listening` / `stopped` | `arteria.serve.listening` / `.stopped` |
| `fsync failed` / `rollback failed` / `state write failed` / `dead letter write failed` / `retention failed` / `expiry failed` / `final sync failed` | `arteria.storage.fsync_failed`, `.rollback_failed`, `.state_write_failed`, `.dead_letter_write_failed`, `.retention_failed`, `.expiry_failed`, `.final_sync_failed` |
| `peer link up` / `peer link closed` / `peer subscribe failed` / `peer request failed` / `peer error` / `peer did not answer in time` / `topology merge refused` | `arteria.cluster.peer_up`, `.peer_link_closed`, `.peer_subscribe_failed`, `.peer_request_failed`, `.peer_error`, `.peer_timeout`, `.topology_merge_refused` |

Tests assert every emitted `(event, msg)` pair is known and no two events share a name. Errors keep `error.type` as a stable short category (for example `io`, `timeout`, `invalid`) and `error.message` as the detail; if that split is not available at a call site yet, put the detail in `error.message`.

### 3.4 Bounds

The ring buffer must stay bounded when entries carry fields and context. Per record: at most 32 attributes, key <= 64 bytes, value <= 1024 bytes, total serialized record <= 4 KiB; over-limit values are truncated with a `truncated` attribute. `LOG_HISTORY` stays 2,000 entries / 1,000 on trim, plus a total-byte budget (for example 4 MiB) that trims the oldest entries regardless of count.

## 4. Correlation with traces

No broker spans yet. Logs carry trace context when a caller supplies it:

- **Messages.** `Record` headers are already `str -> str` (`wire/`). When a client puts a W3C `traceparent` header on a message, the broker parses it with `pkg/otel` (or a small strict parser) and attaches `trace_id`/`span_id`/`trace_flags` to logs about that message: dead-letter, redrive and any future per-message warning. Invalid or missing headers are ignored (no warning spam).
- **Admin HTTP.** The admin request parser can read `traceparent` from request headers and attach it to `admin request refused` and future admin logs; responses may echo nothing.
- **Sessions.** Connection lifecycle and declare logs get trace context only if a later protocol revision adds `traceparent` to `HELLO` or `DECLARE_*`. That is explicitly a separate protocol change (section 8) and not needed for OTLP log compatibility.
- **Broker-internal failures** (fsync, state write, retention) have no caller trace and omit trace/span IDs.

When broker tracing lands, `pkg/otel` spans use the same IDs and the log pipeline writes them into the same fields; no log schema change is needed.

## 5. Outputs

One pipeline: emitters produce `LogEvent`; a sink layer renders/writes it.

| Sink | Default | Behavior |
| --- | --- | --- |
| Admin ring + `/api/logs` | always on | stores structured entries (`LogEntry` gains `event`, `severity_number`, `fields`, `trace_id`, `span_id`; `line` kept for old readers and rendered in the configured format). Existing filters stay; add `event=` and `trace_id=` query params. Bounded by count + bytes. |
| stderr | on | format configurable: `logfmt` (default) or `json` (one OTel-shaped JSON object per line). `logfmt` output keeps current field order and quoting; JSON uses camelCase OTel fields: `timestamp`, `observedTimestamp`, `severityText`, `severityNumber`, `body`, `event.name` attribute, `attributes`, `resource`, `scope`, optional `traceId`/`spanId`/`traceFlags`. |
| OTLP/HTTP | off until configured | exports `LogRecord`s to `<endpoint>/v1/logs` with protobuf (default) or JSON, optional gzip, auth headers. Only logs; traces stay a future `pkg/otel` change. |
| `arteria ctl logs` / TUI | unchanged UX | `ctl logs` keeps printing one line per entry (config format), adds `--event` and `--trace`; TUI renders from structured `LogEntry` instead of parsing `line` where practical. |

`logfmt` remains the safe default: containers and existing `grep`/line pipelines keep working, and JSON/OTLP are opt-in. `/metrics` keeps serving Prometheus.

## 6. Configuration

Add a `[log]` table. Change `broker/config.blood` and `deploy/arteria.toml` (and the comments in `deploy/container.toml`) together, with defaults:

```toml
[log]
format = "logfmt"              # logfmt | json
level = "info"                 # debug | info | warn | error; entries below are not written or kept
service_name = "arteria"
environment = ""               # deployment.environment.name; omitted when empty
# OTLP/HTTP log export. Empty endpoint disables export; the standard OTEL_* variables below
# are used when set and take precedence over these file values.
otlp_endpoint = ""             # e.g. "http://127.0.0.1:4318" (logs go to /v1/logs)
otlp_protocol = "http/json"    # OTLP/HTTP JSON; use a local collector for protobuf/HTTPS
otlp_timeout_ms = 5000
otlp_batch = 256               # max records per export request
otlp_flush_ms = 1000           # max time a record waits in the queue
otlp_queue = 2048              # bounded queue; overflow drops and counts
otlp_shutdown_ms = 2000        # flush deadline on stop
# API keys and headers come from the environment, never the file:
# OTEL_EXPORTER_OTLP_LOGS_ENDPOINT, OTEL_EXPORTER_OTLP_HEADERS, OTEL_EXPORTER_OTLP_COMPRESSION,
# OTEL_SERVICE_NAME, OTEL_RESOURCE_ATTRIBUTES
```

Precedence: `OTEL_EXPORTER_OTLP_LOGS_ENDPOINT` / `OTEL_EXPORTER_OTLP_ENDPOINT` > `[log] otlp_endpoint`; `OTEL_SERVICE_NAME` > `[log] service_name`; `OTEL_EXPORTER_OTLP_HEADERS` and `OTEL_EXPORTER_OTLP_COMPRESSION` only come from env. Secrets never appear in `arteria.toml`, `Config` `Show`, logs or error messages; header values use `std.Redacted`.

The container image needs no change: stderr output is captured as before, and an OTLP endpoint can be injected with env vars or `arteria.toml`.

## 7. Export architecture and reliability

- **Never block the poll loop.** On the loop, emit the record into the admin ring and enqueue a copy with an OTLP sink if configured. Queue full drops newest, increments `arteria_log_export_dropped_total`, and continues. Rendering stderr stays as today unless the async writer task (below) is taken.
- **Background exporter.** A dedicated worker drains a bounded queue, batches by `otlp_batch` or `otlp_flush_ms`, and POSTs OTLP/HTTP with `otlp_timeout_ms`, bounded retries honoring `Retry-After`, and gzip when `OTEL_EXPORTER_OTLP_COMPRESSION=gzip`. The worker must not log through the exporter (recursion guard); exporter failures go to stderr at most once per failed batch/rate-limited and to Prometheus metrics.
- **Reuse first, new codec last — resolved in phase 3.** `pkg/log/otlp` has OTLP/HTTP log encoding and a queue/worker, but it is tied to `std.Log`/`provide` and its resource writer only emits `service.name`, while pulling `http`, `proto` and `schedule` into the binary. The phase 3 spike chose the fallback: a small internal OTLP/HTTP JSON client and bounded background queue in `broker/log_export.blood` with no new package dependencies. It speaks cleartext `http://` to an IP literal or `localhost` collector and rejects `https://` and protobuf (`otlp_protocol` must be `http/json`). Moving to the shared package and TLS/protobuf is future work once the broker needs direct HTTPS.
- **TLS caveat.** Remote HTTPS endpoints would rely on Blood's `pkg/http` TLS, which is currently marked unaudited and is not wired into this exporter. Point the broker at a local OTel Collector, Datadog Agent or Elastic Agent over loopback or a private network; direct HTTPS intake is out of scope for now, matching the existing "no TLS on client/peer ports yet" posture.
- **Shutdown.** On SIGTERM/SIGINT, after the broker drains and syncs, flush the OTLP queue up to `otlp_shutdown_ms`, then stop; a slow or dead collector must not delay exit beyond the deadline. Log the dropped count on stderr if nonzero.
- **Metrics.** Add to `/metrics`: `arteria_logs_emitted_total{level}`, `arteria_log_export_sent_total`, `arteria_log_export_failed_total`, `arteria_log_export_dropped_total`, `arteria_log_export_queue` (gauge), `arteria_log_export_last_success_timestamp_seconds`. No cardinality on event/attributes.
- **Level filtering.** `log.level` filters both sinks and the admin ring at emit time, so filtered debug events cost nothing. Level remains per-broker, not per-topic.
- **Async stderr (optional, after export works).** Replace direct `eprintln` in `Server.log_events` with the same bounded queue consumed by one writer task, so a blocked stderr pipe cannot freeze the poll loop. Keep ordering, drain on shutdown, count drops; errors should bypass info drops if the queue policy allows. Treat as a separate change because it affects crash-time log visibility.

## 8. Phases and acceptance

### Phase 1: Schema, events, attributes, logfmt compatibility

- Extend `LogEvent` with `event`, trace fields; update constructors and all ~30 emitters; canonical attribute keys; stable event names table in code/tests.
- Keep `logfmt` default output and quoting; document changed key names in `README.md`/`docs/admin.md` and update tests (`broker/admin_tests.blood`, `broker/tui_tests.blood`, `broker/ctl_tests.blood` where fixed lines are asserted).
- Ring stores structured fields with per-record and total-byte bounds; `/api/logs` and TUI use them.
- Severity number mapping helper; tests for mapping and for every event name being unique/known.

**Done when:** default stderr stays logfmt, all existing tests pass with updated golden lines, `/api/logs` includes structured fields, `blood check` and `blood lint` pass.

### Phase 2: Config, levels, JSON output, correlation

- `[log]` config in `config.blood` + `deploy/arteria.toml` + `container.toml`; `config_tests.blood` for defaults/validation/env precedence.
- JSON formatter matching section 5; level filter; `event=`/`trace_id=` filters in `/api/logs`, `ctl logs --event/--trace`.
- Parse `traceparent` from message headers (using `pkg/otel` or a small strict parser) and admin request headers; attach context to dead-letter/redrive/admin-refusal logs; tests for valid, invalid and absent headers.
- Trace IDs appear in logfmt only when present (`trace_id=... span_id=...`) so unrelated lines stay short; JSON includes them when present.

**Done when:** `format = "json"` emits one self-contained OTel-shaped line per event with resource/scope; `traceparent` on a dead-lettered message shows the same trace ID in the broker line; default `info` lines are unchanged except canonical keys.

### Phase 3: OTLP/HTTP log export (done)

- Spike `pkg/log/otlp` integration (section 7); implement exporter behind `otlp_endpoint`/`OTEL_*` env, bounded queue, batching, gzip, retry, recursion guard, shutdown flush, redacted headers.
- Add export metrics to `/metrics`; `/api/logs` stays independent if export is down.
- Resource attributes (section 3.2), OTLP `LogRecord` mapping: `timeUnixNano` (event wall time), `observedTimeUnixNano`, `severityNumber`, `severityText`, `body` string, attributes (typed ints where the event declares them), `traceId`/`spanId`/`flags`, scope, resource.
- Tests: fake transport/collector; queue overflow drops + metric; 429/503 retry; timeout and shutdown deadline; export disabled by default; exporter failures never break broker startup or stop logging.

**Done when:** running with a local OTel Collector (debug/logging exporter) shows broker logs with service/resource attributes, severity and trace IDs; killing the collector does not stall publishes or block shutdown past `otlp_shutdown_ms`.

### Phase 4: Documentation and vendor recipes (done)

- New `docs/logging.md`: format reference, event/attribute catalog, `[log]` keys, `OTEL_*` env, correlation, verification with `otelcol-contrib` debug exporter.
- Recipes (config snippets, not broker code): OTel Collector OTLP receiver -> Datadog exporter or Datadog Agent OTLP logs intake; OTel Collector/EDOT -> Elastic APM Server/Elasticsearch; mention that API keys belong in collector/agent env, not `arteria.toml`.
- Update `README.md` Operate section and `docs/admin.md` log endpoint fields/filters; note `arteria ctl logs`/TUI behavior.

**Done when:** a reader can point Arteria at a local collector and see logs in Datadog or Elastic with service name, severity and trace correlation, using only config/env; no broker rebuild or vendor library.

### Phase 5 (optional, deferred): Protocol trace context and non-blocking stderr

- Protocol revision adding optional `traceparent` to `HELLO` / `DECLARE_*` / `SUBSCRIBE` with the full protocol checklist (docs, wire, F# Wire, golden frames) so connection and declare logs correlate with app traces.
- Bounded async stderr writer (section 7) if stderr blocking remains a concern; measure default vs async before changing the default.

## 9. Test matrix summary

| Area | Tests |
| --- | --- |
| Model/format | severity mapping, JSON schema golden, logfmt quoting/key order, truncation/bounds |
| Events/attributes | catalog completeness, unique names, canonical keys, per-event attribute tests |
| Config | `[log]` defaults and validation, env precedence, redaction in `Show`/errors |
| Correlation | `traceparent` valid/invalid/absent for message headers and admin headers, context on dead-letter events |
| Admin/ctl/TUI | `/api/logs` structured fields and new filters, ctl filters, TUI rendering with fields/trace, ring byte/total bounds |
| Export | OTLP JSON resource/scope/record encoding, endpoint parsing and rejection of unsafe forms, header env percent-decoding/redaction, queue overflow/drop counters, configured env precedence |
| Live/manual | broker -> local OTel Collector debug exporter; check gzip, auth headers, resource attributes and shutdown flush (`broker/log_export_tests.blood` covers encoding, endpoints and queue deterministically); sample Datadog and Elastic collector configs go in `docs/logging.md` in phase 4 |

All non-network tests stay socket-free and deterministic; the live collector check is a manual smoke, not part of the default test run.

## 10. Decisions to confirm

1. **Canonical keys everywhere** (dotted `arteria.*` in logfmt too) versus keep short logfmt keys and map only in JSON/OTLP. Recommendation: canonical everywhere; two schemas drift and dashboards/queries are written once against the exported keys. This is the one visible default-output change.
2. **Exporter dependency — decided in phase 3:** use the small internal cleartext OTLP/HTTP JSON client (`broker/log_export.blood`) with no new package dependencies; local collector/agent for production, TLS/protobuf deferred. `pkg/log/otlp` remains the option if direct HTTPS/protobuf becomes required.
3. **Direct HTTPS to SaaS intakes:** not supported by this exporter; use a local collector/agent. Documented as a local-collector-only posture, matching the TLS status.
4. **Async stderr writer:** keep synchronous stderr default in phases 1-4 and treat the bounded writer as phase 5 opt-in. Recommendation: yes, separate change after OTLP export is proven.
5. **`LogEntry` API compatibility:** extending `/api/logs` entries with fields is additive; `line` stays for existing consumers. If a breaking cleanup is preferred, bump the admin API shape in one commit and update `ctl`/TUI together.
