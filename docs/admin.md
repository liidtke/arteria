# Administration: HTTP API, `ctl` and `tui`

Arteria exposes one loopback-bound admin HTTP listener (`admin_listen`, default `127.0.0.1:5681`, empty turns it off) plus two clients in the same binary: the scriptable `arteria ctl` and the interactive dashboard `arteria tui`. Both are clients of the same HTTP API, so either can run over SSH on the broker host or directly against a container's published admin port.

## Admin HTTP API

The server is a small GET/POST-only HTTP/1.1 handler in `broker/admin.blood`; it runs on the broker's poll loop, not on a second thread. `/health`, `/ready` and `/metrics` are open. Every `/api/*` route requires `Authorization: Bearer <token>` for a token with `admin = true`.

| Method and path | Auth | What it returns or does |
| --- | --- | --- |
| `GET /health` | open | `ok` while the broker is running |
| `GET /ready` | open | `ready` once recovery has finished and the listeners are open |
| `GET /metrics` | open | Prometheus text exposition (version 0.0.4) |
| `GET /api/topics` | admin | `TopicInfo[]`: name, partitions, stored messages, bytes, limits, `published`, `expired` |
| `GET /api/subscriptions` | admin | `SubscriptionInfo[]`: topics, mode, lag, in-flight, retrying, consumers, delivered, dead-lettered, pending dead letters |
| `GET /api/clients` | admin | `ClientInfo[]`: open sessions with id, name, token, state, connected time, unconfirmed count and subscriptions |
| `GET /api/cluster` | admin | `ClusterInfo`: this node's id, every node with its address, link state, drain flag, messages forwarded there and fallbacks past it, plus topology conflicts and client consumers; `node` is empty outside a cluster |
| `GET /api/logs` | admin | `LogEntry[]` (oldest first), bounded recent broker log history. Query: `count` (default 200, max 1000), `level` (`info`, `warn`, `error`), `grep` substring |
| `GET /api/peek` | admin | `RecordInfo[]`. Query: `topic`, optional `partition`, `from`, `count` (max 1000) |
| `POST /api/redrive` | admin | Copy pending dead letters (or one with `offset`) to the subscription's `$redrive` topic; returns `{ "count": N }` |
| `POST /api/purge` | admin | Drop pending dead letters of `subscription`; returns `{ "count": N }` |
| `POST /api/snapshot` | admin | Sync and copy `data_dir` to `backup_dir/arteria-<ms>`; returns `{ "path": "..." }` |

Admin refusals are recorded in the same structured log as connection and broker events. The log history is in memory only, holds at most 2,000 lines, and is trimmed to its newest half when full, so `/api/logs` never grows without bound and resets on broker restart.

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
arteria ctl logs [--count N] [--level LEVEL] [--grep TEXT]
arteria ctl peek TOPIC [--partition N] [--from N] [--count N]
arteria ctl dlq SUBSCRIPTION [--count N]
arteria ctl redrive SUBSCRIPTION [--offset N]
arteria ctl purge SUBSCRIPTION
arteria ctl snapshot
```

`--admin ADDR:PORT` and `--token TOKEN` override `ARTERIA_ADMIN` and `ARTERIA_ADMIN_TOKEN`. `status` is the human table; `topics`, `subscriptions` and `clients` return JSON; `logs` prints the raw logfmt lines.

## `arteria tui`

`arteria tui [--admin ADDR:PORT] [--token TOKEN]` opens a full-screen terminal dashboard, styled like an `s-tui`/RabbitMQ management view: an orange brand and tab bar, bordered panels, colored rates and Unicode block charts. It polls the admin API once per second and keeps 90 seconds of rate history locally.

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

The console accepts the same commands as `arteria ctl`, without repeating `arteria ctl` or the connection flags: `status`, `topics`, `subscriptions`, `clients`, `logs`, `peek`, `dlq`, `redrive`, `purge`, `snapshot`; plus `help`, `refresh`, `clear` and `quit`. It prints errors inline and keeps the last 2,000 output lines.

### Container example

`deploy/container.toml` ships a sample admin token (`admin-secret`) and publishes the admin port on localhost only in the `Containerfile` comment:

```sh
podman build -t arteria -f deploy/Containerfile deploy
podman run -d --name some-arteria -p 5680:5680 -p 127.0.0.1:5681:5681 \
  -v arteria-data:/data arteria
ARTERIA_ADMIN=127.0.0.1:5681 ARTERIA_ADMIN_TOKEN=admin-secret ./arteria tui
```

Replace the sample token with `arteria hash-token "$TOKEN"` before using the broker anywhere outside localhost. There is no TLS on the admin port yet; keep it on loopback, an SSH tunnel or a private network.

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

`broker/admin_tests.blood` covers request parsing, open and protected routes, clients/logs reporting, log rotation/filtering, peek/redrive/purge, snapshots and `ctl` argument mapping. `broker/tui_tests.blood` covers argument parsing, rate sampling and history bounds, console quoting/wrapping, and headless rendering of every view, including charts and the virtual command line.
