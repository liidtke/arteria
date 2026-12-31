# Administration: HTTP API, `ctl` and `tui`

Arteria exposes one loopback-bound admin HTTP listener (`admin_listen`, default `127.0.0.1:5681`, empty turns it off) plus two clients in the same binary: the scriptable `arteria ctl` and the interactive dashboard `arteria tui`. Both are clients of the same HTTP API, so either can run over SSH on the broker host or directly against a container's published admin port. Log formats, configuration and OTLP export recipes are in [`logging.md`](logging.md).

## Admin HTTP API

The server is a small GET/POST-only HTTP/1.1 handler in `broker/admin.blood`; it runs on the broker's poll loop, not on a second thread. `/health`, `/ready` and `/metrics` are open. `/ready` answers `503` with the free bytes and `disk_free_limit` while the disk alarm is on. Every `/api/*` route requires `Authorization: Bearer <token>` for a token with `admin = true`.

| Method and path | Auth | What it returns or does |
| --- | --- | --- |
| `GET /health` | open | `ok` while the broker is running |
| `GET /ready` | open | `ready` once recovery has finished and the listeners are open; `503` while `[limits] disk_free_limit` is crossed |
| `GET /metrics` | open | Prometheus text exposition (version 0.0.4) |
| `GET /api/topics` | admin | `TopicInfo[]`: name, partitions, stored messages, bytes, limits (`max_bytes`, `max_age_ms`, `min_age_ms`), `published`, `expired` |
| `GET /api/subscriptions` | admin | `SubscriptionInfo[]`: topics, mode, lag, in-flight, retrying, consumers, delivered, dead-lettered, pending dead letters |
| `GET /api/clients` | admin | `ClientInfo[]`: open sessions with id, name, token, state, connected time, unconfirmed count and subscriptions |
| `GET /api/cluster` | admin | `ClusterInfo`: this node's id, every node with its address, link state and how long it has held it (`state_ms`), drain flag, requests in flight there, messages forwarded there with how long their confirms took (`forward_ms` counts per bucket of `arteria_cluster_forward_seconds`, `forward_sum_ms`), and fallbacks past it, plus topology conflicts and client consumers; `node` is empty outside a cluster |
| `GET /api/logs` | admin | `LogEntry[]` (oldest first), bounded recent broker log history. Each entry has `line` (configured format), the stable `event`, `severity_number` (OTel), canonical `fields` (`key`/`value`) and optional `trace_id`/`span_id`. Query: `count` (default 200, max 1000), `level` (`info`, `warn`, `error`), `grep` substring, `event` exact event name, `trace_id` (or `trace`) exact trace id |
| `GET /api/peek` | admin | `RecordInfo[]`. Query: `topic`, optional `partition`, `from`, `count` (max 1000); it stops after the record whose body takes the total past 4 MiB |
| `POST /api/redrive` | admin | Copy pending dead letters (or one with `offset`) to the subscription's `$redrive` topic; returns `{ "count": N }` |
| `POST /api/purge` | admin | Drop pending dead letters of `subscription`; returns `{ "count": N }` |
| `POST /api/subscriptions/<name>/replay` | admin | Rewind an idle subscription to the first stored record at or after `?from_ms=TS`, or to the oldest retained record with `?earliest=true` (clamped to each partition's start); returns `{ "subscription", "earliest", "from_ms", "streams": [{ "topic", "partition", "offset" }] }`. Refuses with `409` while a delivery is in flight or a dead letter is waiting to be copied. The reset is journaled, synced and checkpointed, and logged as `arteria.subscription.replayed` |
| `POST /api/snapshot` | admin | Sync and copy `data_dir` to `backup_dir/arteria-<ms>`; returns `{ "path": "..." }` |

Admin refusals are recorded in the same structured log as connection and broker events. The log history is in memory only, holds at most 2,000 lines, and is trimmed to its newest half when full, so `/api/logs` never grows without bound and resets on broker restart. `/metrics` also exposes `arteria_subscription_oldest_unfinished_seconds{subscription}` (age of the oldest stored message not yet acked or dead-lettered, read from its record on each scrape), `arteria_dedup_ids` (ids the deduplication window holds), the histograms `arteria_fsync_seconds` (each group of topic fsyncs on the flush thread) and `arteria_settle_seconds` (each broker settle on the poll loop), `arteria_logs_emitted_total{level}` and, when `[log] otlp_endpoint` is set, `arteria_log_export_sent_total`, `arteria_log_export_failed_total`, `arteria_log_export_dropped_total`, `arteria_log_export_queue` and `arteria_log_export_last_success_timestamp_seconds`.

`GET /api/clients` also shows connections that have not completed `HELLO` yet (`state = "greeting"`) and connections closing after a refusal (`state = "closing"`). A connection's `subscriptions` are derived from the delivery state's active consumers.

Example:

```sh
curl -H "Authorization: Bearer $ARTERIA_ADMIN_TOKEN" \
  "http://127.0.0.1:5681/api/logs?count=50&level=warn&grep=dead"
```

## `arteria ctl`

`ctl` is non-interactive and prints tables or JSON:

```sh
export ARTERIA_ADMIN=127.0.0.1:5681 ARTERIA_ADMIN_TOKEN=<admin token>
arteria ctl status
arteria ctl topics
arteria ctl subscriptions
arteria ctl clients
arteria ctl cluster
arteria ctl logs [--count N] [--level LEVEL] [--grep TEXT] [--event EVENT] [--trace TRACE_ID]
arteria ctl peek TOPIC [--partition N] [--from N] [--count N]
arteria ctl dlq SUBSCRIPTION [--count N]
arteria ctl redrive SUBSCRIPTION [--offset N]
arteria ctl purge SUBSCRIPTION
arteria ctl replay SUBSCRIPTION --from-ms TS | --earliest
arteria ctl snapshot
```

`--admin ADDR:PORT` and `--token TOKEN` override `ARTERIA_ADMIN` and `ARTERIA_ADMIN_TOKEN`. `status` is the human table; `topics`, `subscriptions` and `clients` return JSON; `logs` prints the raw lines in the configured format (`--event` and `--trace` filter by stable event name and W3C trace id); `cluster` prints this node's view of every node: link state and for how long, requests in flight, messages forwarded, the mean time their confirms took, and fallbacks.

In a cluster, give every node's admin address, separated by commas (`--admin 10.0.0.1:5681,10.0.0.2:5681,10.0.0.3:5681`, or the same in `ARTERIA_ADMIN`), and every command runs on each node with the same token:

- `status` adds a `NODE` column, with a row per topic or subscription and node, sorted by name;
- `logs` merges every node's lines by time, each after its node;
- `cluster` prints each node's view in turn;
- the JSON commands (`topics`, `subscriptions`, `clients`, `peek`, `dlq`) print an array with one `{"node", "admin", "result"}` entry per node;
- `redrive`, `purge`, `replay` and `snapshot` run on every node, which matters because a node's dead letters and data are its own.

A node is named by its cluster id, or by its admin address outside a cluster. A node that cannot be reached or refuses the command is reported on stderr after the output of the others, and `ctl` exits with status 1.

## `arteria tui`

`arteria tui [--admin ADDR:PORT] [--token TOKEN]` opens a full-screen terminal dashboard, styled like an `s-tui`/RabbitMQ management view: an orange brand and tab bar, bordered panels, colored rates and Unicode block charts. It polls the admin API once per second on a background worker (waking the terminal loop through its wake channel), so slow admin answers never stall keyboard input, and keeps 90 seconds of rate history locally.

It is a client only. Run it in one of these ways:

- **Over SSH:** `ssh -t user@broker-host arteria tui` (with the broker's admin listener reachable, or with `ssh -L 5681:127.0.0.1:5681 user@broker-host` and `ARTERIA_ADMIN=127.0.0.1:5681`).
- **Through a container's published admin port:** publish `127.0.0.1:5681:5681` and run the same binary on the workstation with `--admin 127.0.0.1:5681 --token <token>`. No SSH daemon, browser terminal or TUI process is needed inside the container.
- **Inside the container:** `podman exec -it some-arteria arteria tui --token <token>` works too when you want a shell in the container.

### Views

| Key | View | Contents |
| --- | --- | --- |
| `1` / `F1` | Overview | Connections, topic/queue counts, published/s, delivered/s, in-flight, lag and dead-letter totals; two block charts of published and delivered messages/s from the last 90 samples |
| `2` / `F2` | Topics | One row per topic with partitions, stored messages, bytes, published, messages/s rate and a per-row sparkline; a larger selected-topic chart with rate, peak, stored and expired counts |
| `3` / `F3` | Queues | One row per subscription with mode, lag, in-flight, retrying, consumers, dead letters, deliveries/s and a per-row sparkline; a larger selected-queue chart with rate, peak, lag, consumers and dead-letter details |
| `4` / `F4` | Clients | Connected sessions with id, client name, token name, state, age, unconfirmed publishes and subscribed queues |
| `5` / `F5` | Logs | Live tail of the broker's recent logfmt entries, colored by level, with timestamps shortened to `HH:MM:SS` |
| `6` / `F6` | Console | A virtual command line that runs `ctl` commands against the same admin connection and scrolls their output in place |

The Topics and Queues rates are deltas of the cumulative `published` and `delivered` counters between samples; the server remains stateless for history, so multiple TUI viewers do not affect each other. Internal `$$dlq.*` / `$$redrive.*` topics are hidden from the topic list and total publish rate; dead-letter counts remain visible on the subscription rows.

### Keys

| Context | Keys |
| --- | --- |
| Anywhere | `F1`-`F6` jump to a view, `Ctrl+C` quit, `1`-`6` jump outside the console, `Tab`/`Shift+Tab` cycle views, `q` quit outside the console |
| Tables | `↑`/`k` and `↓`/`j` move the selection, `PgUp`/`PgDn` page, `Home`/`g` first, `End`/`G` last |
| Logs | `↑`/`k`, `↓`/`j`, `PgUp`/`PgDn`, `Home`/`End`; scrolling up stops tailing, `End` resumes it |
| Console | Type a command and press `Enter`; `↑`/`↓` browse command history; `PgUp`/`PgDn` scroll output; `Esc` returns to Overview; `Ctrl+L` clears output; `Ctrl+C` quits |
| Anywhere | `r` refreshes immediately |

The console accepts the same commands as `arteria ctl`, without repeating `arteria ctl` or the connection flags: `status`, `topics`, `subscriptions`, `clients`, `logs`, `peek`, `dlq`, `redrive`, `purge`, `replay`, `snapshot`; plus `help`, `refresh`, `clear` and `quit`. It prints errors inline and keeps the last 2,000 output lines.

### Container example

Both the source-built root `Dockerfile` and the local host-built `deploy/Containerfile` ship no tokens. Set `ARTERIA_TOKEN` (client) and `ARTERIA_ADMIN_TOKEN` (admin API), or mount your own config over `/etc/arteria/arteria.toml`. The admin port is plaintext by default; publish it on localhost only, or enable `[admin_tls]` (see [`tls.md`](tls.md)) and use `https://` with `--ca`:

```sh
docker run -d --name some-arteria -p 5680:5680 -p 127.0.0.1:5681:5681 \
  -v arteria-data:/data \
  -e ARTERIA_TOKEN=client-secret -e ARTERIA_ADMIN_TOKEN=admin-secret arteria
ARTERIA_ADMIN=127.0.0.1:5681 ARTERIA_ADMIN_TOKEN=admin-secret ./arteria tui
```

For per-token ACLs, use `arteria hash-token "$TOKEN"` in an `arteria.toml` and run with `-v ./arteria.toml:/etc/arteria/arteria.toml:ro`; all `ARTERIA_*` overrides are listed in [`README.md`](../README.md#container). Keep the admin port on loopback, an SSH tunnel or a private network unless `[admin_tls]` is enabled. With `[admin_tls]`, `arteria ctl` and `arteria tui` take an `https://` address (`--admin https://HOST:5681 --ca ca.crt`, or `ARTERIA_ADMIN=...`, `ARTERIA_ADMIN_CA`, `ARTERIA_ADMIN_SERVER_NAME`). Remember to disable or replace the plaintext container healthcheck when the admin port uses TLS.

## Screenshots

Captured from a live broker with three topics, three subscriptions, four connected clients and ongoing publish/consume traffic:

| View | Screenshot |
| --- | --- |
| Overview and throughput graphs | `screenshots/overview.png` |
| Topics with rates and sparklines | `screenshots/topics.png` |
| Queues with rates and sparklines | `screenshots/queues.png` |
| Connected clients | `screenshots/clients.png` |
| Logs | `screenshots/logs.png` |
| Virtual command line | `screenshots/console.png` |

![Overview](screenshots/overview.png)

![Queues](screenshots/queues.png)

![Logs](screenshots/logs.png)

![Console](screenshots/console.png)

## Tests

`broker/admin_tests.blood` covers request parsing, open and protected routes, clients/logs reporting, log rotation/filtering, peek/redrive/purge, subscription replay, snapshots and the disk alarm. `ctl/ctl_tests.blood` covers `ctl` arguments, merging and the admin client; `tui/tui_tests.blood` covers argument parsing, rate sampling and history bounds, console quoting/wrapping, and headless rendering of every view, including charts and the virtual command line.
