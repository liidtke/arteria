# Logging

Arteria writes one structured log record per event. By default it renders `logfmt` on stderr and keeps a bounded copy in memory for `/api/logs`; the record also has a stable event name, canonical `arteria.*` attributes and OpenTelemetry severity, and can be rendered as JSON or exported as OTLP/HTTP logs to any compatible collector (OpenTelemetry Collector, Datadog Agent, Elastic Agent/APM Server).

See [`otel-logging-plan.md`](otel-logging-plan.md) for the design and milestones.

## Quick start

Default config (logfmt on stderr, no export):

```toml
[log]
format = "logfmt"
level = "info"
service_name = "arteria"
environment = ""
otlp_endpoint = ""
```

Example line:

```text
ts=2026-12-27T03:06:34.289459375Z level=info msg="client connected" arteria.conn.id=1 arteria.client.name=works-app arteria.token.name=app
```

Send logs to a local OpenTelemetry Collector with the debug exporter:

```toml
[log]
otlp_endpoint = "http://127.0.0.1:4318"
service_name = "arteria"
environment = "dev"
```

```yaml
# collector.yaml
receivers:
  otlp:
    protocols:
      http:
        endpoint: 127.0.0.1:4318
processors:
  batch: {}
exporters:
  debug:
    verbosity: detailed
service:
  pipelines:
    logs:
      receivers: [otlp]
      processors: [batch]
      exporters: [debug]
```

```sh
docker run --rm -p 127.0.0.1:4318:4318 \
  -v "$PWD/collector.yaml:/etc/otelcol-contrib/config.yaml" \
  otel/opentelemetry-collector-contrib
```

Start the broker with the config above and logs arrive at `POST /v1/logs` as OTLP/HTTP JSON. Each record carries `service.name`, `service.version`, `service.instance.id`, `scope.name = "arteria"`, `severityText`/`severityNumber`, `body`, `event.name`, the event's attributes, and trace context when present.

Alternatively configure through the standard environment and leave `[log]` at its defaults:

```sh
export OTEL_EXPORTER_OTLP_LOGS_ENDPOINT=http://127.0.0.1:4318
export OTEL_SERVICE_NAME=arteria
export OTEL_RESOURCE_ATTRIBUTES=deployment.environment.name=dev
./arteria serve arteria.toml
```

## Record model

Every event has the same fields:

| Field | Meaning |
| --- | --- |
| `timestamp` / `ts` | Wall-clock time when the event is emitted (RFC 3339 in text, Unix nanoseconds in OTLP) |
| `observedTimestamp` | Export time; equal to `timestamp` in this build |
| `level` / `severityText` | Lower-case `debug`, `info`, `warn`, `error` in logfmt; upper-case severity text in JSON/OTLP |
| `severityNumber` | OpenTelemetry severity number (see below) |
| `event` / `event.name` | Stable machine event name (`arteria.*`), safe to alert and filter on |
| `msg` / `body` | Human-readable message; kept stable for existing readers |
| attributes | Canonical `arteria.*` / `error.message` key/value pairs; strings in logfmt and JSON (OTLP `stringValue`) |
| `traceId`, `spanId`, `traceFlags` | Optional W3C trace context; omitted when unknown |

### Severity mapping

| Arteria level | OTel severity text | OTel severity number |
| --- | --- | --- |
| `debug` | `DEBUG` | 5 |
| `info` | `INFO` | 9 |
| `warn` | `WARN` | 13 |
| `error` | `ERROR` | 17 |

`log.level` is the minimum level. Filtered events are not written to stderr, kept in `/api/logs`, or exported. There are currently no `debug` events; the level is reserved for diagnostics.

### Resource and scope

Resource attributes are identical for every record from one process:

| Resource attribute | Source |
| --- | --- |
| `service.name` | `[log] service_name` (default `arteria`); `OTEL_SERVICE_NAME` overrides it |
| `service.version` | Broker version (`0.1.0`) |
| `service.instance.id` | Cluster node id when `[cluster]` is configured, otherwise a random per-process `arteria-<16 hex>` |
| `deployment.environment.name` | `[log] environment`, or `OTEL_RESOURCE_ATTRIBUTES` when set; omitted when empty |
| `telemetry.sdk.name` / `.language` | `blood` (OTLP export) |
| `telemetry.sdk.version` | `0.1.0` (OTLP export) |

Scope: `name = "arteria"`, `version = "0.1.0"`.

### Formats

**logfmt** (default on stderr, one line per event; field values quote when they contain spaces, `=`, quotes, backslashes or non-ASCII):

```text
ts=... level=info msg="listening" arteria.addr=127.0.0.1:5680 arteria.admin.addr=127.0.0.1:5681 arteria.data_dir=data
```

Trace IDs appear in logfmt only when present (`trace_id=... span_id=...`). Stable event names are visible in JSON, `/api/logs` and OTLP; logfmt keeps the existing `msg` and attribute keys.

**JSON** (`[log] format = "json"`): one OTel-shaped JSON object per line on stderr:

```json
{"timestamp":"2026-12-27T03:06:34.289459375Z","observedTimestamp":"2026-12-27T03:06:34.289459375Z","severityText":"INFO","severityNumber":9,"body":"listening","attributes":{"event.name":"arteria.serve.listening","arteria.addr":"127.0.0.1:5680"},"resource":{"service.name":"arteria","service.version":"0.1.0","service.instance.id":"arteria-45144001fa665648"},"scope":{"name":"arteria","version":"0.1.0"}}
```

Trace fields are added as `"traceId"`, `"spanId"`, `"traceFlags"` when the event has trace context.

**OTLP/HTTP JSON** (`otlp_endpoint` set): `POST <endpoint>/v1/logs` with `Content-Type: application/json` (and `Content-Encoding: gzip` when enabled). The payload is an OTLP `ExportLogsServiceRequest`:

```json
{"resourceLogs":[{"resource":{"attributes":[{"key":"service.name","value":{"stringValue":"arteria"}}]},"scopeLogs":[{"scope":{"name":"arteria","version":"0.1.0"},"logRecords":[{"timeUnixNano":"1766707200000000000","observedTimeUnixNano":"1766707200000000000","severityNumber":9,"severityText":"INFO","body":{"stringValue":"listening"},"attributes":[{"key":"event.name","value":{"stringValue":"arteria.serve.listening"}}]}]}]}]}
```

## Event catalog

| Event | Level | Body | Attributes |
| --- | --- | --- | --- |
| `arteria.serve.listening` | info | `listening` | `arteria.addr`, `arteria.admin.addr`, `arteria.data_dir` |
| `arteria.serve.stopped` | info/error | `stopped` | `error.message` on failure (written after the broker closes; see the note below) |
| `arteria.serve.accept_failed` | error | `accept failed` | `arteria.listener`, `error.message` (rate-limited) |
| `arteria.client.connected` | info | `client connected` | `arteria.conn.id`, `arteria.client.name`, `arteria.token.name` |
| `arteria.client.closed` | info | `connection closed` | `arteria.conn.id` |
| `arteria.client.refused` | warn | `client refused` | `arteria.conn.id` |
| `arteria.topic.declared` | info | `topic declared` | `arteria.topic.name`, `arteria.topic.partitions`, `arteria.token.name` |
| `arteria.subscription.declared` | info | `subscription declared` | `arteria.subscription.name`, `arteria.subscription.topics`, `arteria.subscription.mode`, `arteria.token.name` |
| `arteria.subscription.replayed` | info | `subscription replayed` | `arteria.subscription.name`, `arteria.replay.earliest`, `arteria.replay.from_ms`, `arteria.replay.now_ms`, plus admin request trace context when present |
| `arteria.message.dead_lettered` | warn | `dead-lettered` | `arteria.subscription.name`, `arteria.topic.name`, `arteria.partition.index`, `arteria.offset`, `arteria.attempts`, `arteria.reason`, plus `traceparent` from the message when present |
| `arteria.message.expired` | warn | `expired by max_age` | `arteria.topic.name`, `arteria.records` |
| `arteria.dead_letters.redriven` | info | `dead letters redriven` | `arteria.subscription.name`, `arteria.count`, plus admin request trace context when present |
| `arteria.dead_letters.partly_redriven` | warn | `dead letters partly redriven` | `arteria.subscription.name`, `arteria.count`, `error.message`, plus admin trace context |
| `arteria.dead_letters.purged` | info | `dead letters purged` | `arteria.subscription.name`, `arteria.count`, plus admin trace context |
| `arteria.snapshot.written` | info | `snapshot written` | `arteria.path`, `arteria.bytes`, plus admin trace context |
| `arteria.admin.refused` | warn | `admin request refused` | `arteria.path`, plus admin request trace context |
| `arteria.storage.fsync_failed` | error | `fsync failed` | `arteria.topic.name`, `arteria.partition.index`, `error.message` |
| `arteria.storage.write_failed` | error | `write failed` | `arteria.topic.name`, `arteria.partition.index`, `error.message` |
| `arteria.storage.read_failed` | error | `read failed` | `arteria.subscription.name`, `arteria.topic.name`, `arteria.partition.index`, `arteria.offset`, `error.message` |
| `arteria.storage.rollback_failed` | error | `rollback failed` | `arteria.topic.name`, `error.message` |
| `arteria.storage.state_write_failed` | error | `state write failed` | `arteria.subscription.name`, `error.message` |
| `arteria.storage.dead_letter_write_failed` | error | `dead letter write failed` | `arteria.subscription.name`, `error.message`, `arteria.rollback_error` |
| `arteria.storage.retention_failed` | error | `retention failed` | `arteria.topic.name`, `error.message` |
| `arteria.storage.expiry_failed` | error | `expiry failed` | `arteria.topic.name`, `error.message` |
| `arteria.storage.final_sync_failed` | error | `final sync failed` | `error.message` |
| `arteria.cluster.peer_up` | info | `peer link up` | `arteria.node.id` |
| `arteria.cluster.peer_link_closed` | warn | `peer link closed` | `arteria.node.id`, `arteria.reason` |
| `arteria.cluster.peer_subscribe_failed` | warn | `peer subscribe failed` | `arteria.node.id`, `arteria.subscription.name`, `error.message` |
| `arteria.cluster.peer_request_failed` | warn | `peer request failed` | `arteria.node.id`, `error.message` |
| `arteria.cluster.peer_error` | warn | `peer error` | `arteria.node.id`, `error.message` |
| `arteria.cluster.peer_timeout` | warn | `peer did not answer in time` | `arteria.node.id`, `arteria.timeout_ms` |
| `arteria.cluster.topology_merge_refused` | warn | `topology merge refused` | `arteria.node.id`, `error.message` |

The catalog is also defined in `broker/log.blood` as `EVENT_*` constants and `LOG_EVENTS`. `arteria.serve.stopped` is emitted by `main` after `serve` returns and the exporter has shut down, so it goes to stderr only; all events while the broker runs are kept in `/api/logs` and exported when OTLP is enabled.

Attribute keys are stable: `arteria.conn.id`, `arteria.client.name`, `arteria.token.name`, `arteria.topic.name`, `arteria.topic.partitions`, `arteria.subscription.name`, `arteria.subscription.topics`, `arteria.subscription.mode`, `arteria.replay.earliest`, `arteria.replay.from_ms`, `arteria.replay.now_ms`, `arteria.partition.index`, `arteria.offset`, `arteria.attempts`, `arteria.reason`, `arteria.records`, `arteria.count`, `arteria.path`, `arteria.bytes`, `arteria.addr`, `arteria.admin.addr`, `arteria.data_dir`, `arteria.node.id`, `arteria.timeout_ms`, `arteria.rollback_error`, `error.message`.

## Trace correlation

The broker does not create spans yet, but it preserves W3C trace context supplied by callers:

- **Messages:** put a W3C `traceparent` header on a message (`00-<32 lowercase hex trace-id>-<16 lowercase hex span-id>-<2 lowercase hex flags>`). Message headers are `str -> str` in the wire protocol, so no protocol change is needed. When the message is dead-lettered, `arteria.message.dead_lettered` carries the same `traceId`/`spanId`/`flags`. The header is kept on the dead-letter copy and survives redrive.
- **Admin HTTP:** send `traceparent: ...` on a request to the admin server. `arteria.admin.refused` and events caused by redrive, purge, replay or snapshot carry its trace context. Duplicate or malformed `traceparent` headers are ignored.
- Invalid, all-zero, uppercase or absent headers are ignored silently; events without context omit trace fields.
- Session and declare events (connect, declare) have no trace context until a protocol revision adds optional trace headers to `HELLO`/`DECLARE_*`.

Datadog and Elastic both correlate logs with traces through the OTLP `traceId`/`spanId` fields automatically.

## Configuration

All keys live in `[log]` in `arteria.toml`; the same defaults are listed in `deploy/arteria.toml` and `deploy/container.toml`.

| Key | Default | Meaning |
| --- | --- | --- |
| `format` | `logfmt` | `logfmt` or `json` for stderr and the admin `line` field |
| `level` | `info` | Minimum level: `debug`, `info`, `warn`, `error` |
| `service_name` | `arteria` | `service.name` resource attribute |
| `environment` | empty | `deployment.environment.name`; omitted when empty |
| `otlp_endpoint` | empty | OTLP/HTTP JSON base URL; empty disables export. Only `http://` with an IP literal or `localhost` is accepted; logs are posted to `<base>/v1/logs` |
| `otlp_protocol` | `http/json` | Only `http/json` is supported in this build |
| `otlp_timeout_ms` | `5000` | Per-request connect/write/read deadline (100–600000) |
| `otlp_batch` | `256` | Maximum records per export request |
| `otlp_flush_ms` | `1000` | Maximum time a record waits for a batch |
| `otlp_queue` | `2048` | Bounded queue capacity; overflow drops newest records and increments `arteria_log_export_dropped_total` |
| `otlp_shutdown_ms` | `2000` | Flush deadline when the broker stops |

Environment variables override file values:

| Environment variable | Effect |
| --- | --- |
| `ARTERIA_LOG_FORMAT`, `ARTERIA_LOG_LEVEL` | Override `format` and `level` |
| `OTEL_SERVICE_NAME` | Overrides `service_name` |
| `OTEL_RESOURCE_ATTRIBUTES` | Comma-separated `key=value`; recognized keys are `service.name` and `deployment.environment.name` |
| `OTEL_EXPORTER_OTLP_LOGS_ENDPOINT` | Endpoint for logs, wins over the generic endpoint and `[log] otlp_endpoint` |
| `OTEL_EXPORTER_OTLP_ENDPOINT` | Generic endpoint when the logs-specific one is unset |
| `OTEL_EXPORTER_OTLP_HEADERS` | Comma-separated `name=value` request headers, values `%XX`-decoded (`+` stays literal). Never put keys in `arteria.toml` |
| `OTEL_EXPORTER_OTLP_COMPRESSION` | `gzip` enables request gzip; `none` (default) disables it |

Secrets in headers are held in `std.Redacted<str>` and never appear in `Show`, logs or error messages.

### Export behavior

- The poll loop only enqueues a record and updates the admin ring; a background worker batches and POSTs. A slow or down collector never blocks publishes, deliveries or `ctl`.
- Retries: up to 2 retries with 100/200 ms backoff on HTTP `429`, `502`, `503`, `504` and transport/timeout errors, bounded by the timeout and shutdown deadline.
- Queue full drops the newest record and counts it; failures count the affected batch and print one stderr line per distinct error message (never header values).
- On SIGTERM/SIGINT the channel closes after the broker drains and syncs, the worker flushes within `otlp_shutdown_ms`, and any leftover records are counted as failed.
- **Transport limits:** OTLP/HTTP JSON export speaks cleartext HTTP/1.1 to an IP literal or `localhost` only. `https://` endpoints and `http/protobuf` are rejected; route remote or TLS-protected intakes through a local collector/agent. A local collector over loopback or a private network is the intended deployment.

## Admin API, `ctl`, TUI and metrics

`GET /api/logs` (admin token) returns entries oldest first (max 1000, default 200) with `seq`, `ts_ms`, `level`, `msg`, `line`, `event`, `severity_number`, `fields` (`key`/`value`), and optional `trace_id`/`span_id`/`trace_flags`. Filters: `count`, `level`, `grep`, `event`, `trace_id` (alias `trace`).

```sh
arteria ctl logs --count 100 --level warn
arteria ctl logs --event arteria.message.dead_lettered
arteria ctl logs --trace 4bf92f3577b34da6a3ce929d0e0e4736
```

`arteria tui` shows the same entries in the Logs tab (rendering structured fields when the configured format is JSON). Independent of the format, `/api/logs` exposes the structured record.

Memory bounds: at most 2,000 entries (trimmed to 1,000 when over), 4 MiB total, 32 attributes per entry, 64-byte keys, 1024-byte values and 4096-byte lines; cut fields get `truncated=true`.

`/metrics` adds `arteria_logs_emitted_total{level}` and, when export is configured: `arteria_log_export_sent_total`, `arteria_log_export_failed_total`, `arteria_log_export_dropped_total`, `arteria_log_export_queue` and `arteria_log_export_last_success_timestamp_seconds`.

## Vendor recipes

Both Datadog and Elastic ingest OTLP logs, so no vendor library or broker change is needed. Keep API keys in the collector/agent environment, never in `arteria.toml`.

### Datadog

**Option A — Datadog Agent OTLP receiver (loopback).** Enable the Agent's OTLP HTTP receiver in `datadog.yaml` (Agent 7.48+ supports OTLP logs) and start it with `DD_API_KEY` and logs enabled (`DD_LOGS_ENABLED=true`):

```yaml
otlp_config:
  receiver:
    protocols:
      http:
        endpoint: 127.0.0.1:4318
```

Then point Arteria at the Agent:

```toml
[log]
otlp_endpoint = "http://127.0.0.1:4318"
service_name = "arteria"
environment = "prod"
```

**Option B — OpenTelemetry Collector with the Datadog exporter.** Keep the Collector receiver/pipeline above and replace the debug exporter:

```yaml
exporters:
  datadog:
    api:
      site: ${env:DD_SITE}
      key: ${env:DD_API_KEY}
service:
  pipelines:
    logs:
      receivers: [otlp]
      processors: [batch]
      exporters: [datadog]
```

Run the Collector with `DD_API_KEY` and `DD_SITE` in its environment; Arteria talks only to `http://127.0.0.1:4318`.

Useful Datadog queries: `service:arteria`, `@event.name:arteria.message.dead_lettered`, `@arteria.subscription.name:works-a`, `@error.message:*`, and `@trace_id:4bf92f3577b34da6a3ce929d0e0e4736` (the timestamp/severity map to Datadog log attributes; trace IDs correlate logs with APM traces).

### Elastic

**Option A — OpenTelemetry Collector with the Elasticsearch exporter** (works with the standard Collector or Elastic's EDOT Collector):

```yaml
extensions:
  basicauth/client:
    client_auth:
      username: ${env:ES_USER}
      password: ${env:ES_PASSWORD}
exporters:
  elasticsearch:
    endpoints: ["https://elasticsearch:9200"]
    auth:
      authenticator: basicauth/client
    logs_index: "logs-arteria"
    mapping:
      mode: ecs
service:
  extensions: [basicauth/client]
  pipelines:
    logs:
      receivers: [otlp]
      processors: [batch]
      exporters: [elasticsearch]
```

Pass `ES_USER`/`ES_PASSWORD` in the Collector environment; Arteria posts to `http://127.0.0.1:4318`. Records land in `logs-arteria` with ECS mapping so Kibana shows `service.name`, `log.level`, `event.original`/`message` and trace correlation fields.

**Option B — Elastic APM Server OTLP intake.** If the APM Server (or the Elastic Agent/EDOT Collector OTLP receiver) exposes `/v1/logs` — usually on port `8200` — point Arteria at it and supply its API key or secret token through the percent-encoded `OTEL_EXPORTER_OTLP_HEADERS`:

```sh
export OTEL_EXPORTER_OTLP_LOGS_ENDPOINT=http://apm-server:8200
export OTEL_EXPORTER_OTLP_HEADERS='Authorization=ApiKey%20<id:api_key>'
./arteria serve arteria.toml
```

(For a secret token use `Authorization=Bearer%20<secret>`.) Check the OTLP intake settings for your Elastic Stack version; with the APM Server route, logs and traces share the same service and trace IDs in Kibana Observability.

## Limitations and next steps

- OTLP/HTTP JSON export is cleartext HTTP/1.1 only; TLS and protobuf are not wired there (use a local collector/agent for remote intakes). Broker/client/admin TLS is configured separately ([`tls.md`](tls.md)).
- Logs are best-effort; there is no on-disk spool in the broker. Durable buffering, sampling and routing belong in the collector.
- Broker tracing/Otlp traces and OTLP metrics are not exported; Prometheus `/metrics` remains the metrics endpoint and broker spans are future work (`pkg/otel`).
- `arteria.serve.stopped` is stderr-only as described above; an optional async stderr writer remains a later change (plan phase 5).
- The exporter validates the endpoint at startup; an invalid `OTEL_EXPORTER_OTLP_*` endpoint makes `arteria serve` exit with status 1.
