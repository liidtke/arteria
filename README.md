# Arteria

A small self-hosted message broker: one binary, at-least-once delivery, retries and dead letters, fanout to subscriptions and competing consumers inside each. Design: `docs/plan.md`. Wire protocol: `docs/protocol.md`.

Status: phases 0 to 3 and most of 5. The broker runs: declare topics and subscriptions, publish with confirms (after the write by default, after fsync with `sync = "group"`), consume with credit, ack, nack with retry and dead letters, ordered and shared subscriptions, token permissions and clean shutdown. The F# client and a Wolverine transport work against it (`client/dotnet/README.md`). The Blood client (`client/blood/README.md`) has connection, declares, confirmed publish (single or pipelined split batches), consume with credit, ack/nack/extend and reconnect with backoff across a node list. Operations: structured logs, Prometheus metrics, an admin API with `arteria ctl` (status, clients, logs, peek, dead letter redrive and purge, snapshots), a terminal dashboard `arteria tui` and a container image. Works (`~/Projects/works`) uses the F# client for its integration events. Not done: collecting concurrent Blood publishes into shared frames and the `works.events` integration (phase 4).

## Benchmark

Arteria against RabbitMQ 4.3.5 (durable classic queues, publisher confirms) with the same messages and the same topic and queue layout: six topics, two subscriptions, bodies from a few bytes to 4 KB. Arteria runs twice: with `sync = "group"` (confirm after fsync) and with the default `sync = "interval"` (confirm after the write, fsync every 100 ms), which is what RabbitMQ classic queues do. Medians of 3 quick runs on one machine. Method and full tables: [`bench/README.md`](bench/README.md).

| | Arteria, group | Arteria, interval | RabbitMQ classic |
| --- | ---: | ---: | ---: |
| Idle memory (RSS) | 3.7 MiB | 3.7 MiB | 207 MiB |
| Peak memory after a 5,000 message backlog | 13.4 MiB | 12.8 MiB | 228 MiB |
| CPU for 500 msg/s over 7 s | 0.33 s | 0.18 s | 0.96 s |
| Confirm p50 at 500 msg/s | 1.05 ms | 0.04 ms | 0.18 ms |
| CPU for a 10,000 message burst | 0.08 s | 0.06 s | 0.54 s |
| Burst publish rate | 60,627 msg/s | 146,664 msg/s | 99,941 msg/s |
| Backlog drain rate | 237,123 msg/s | 233,761 msg/s | 109,376 msg/s |
| Start to first connection | 9 ms | 16 ms | 1,147 ms |
| Binary or image | 1.9 MB | 1.9 MB | 256.6 MB |

Arteria uses a fraction of RabbitMQ's CPU and memory on this traffic. With the default `sync = "interval"` it also publishes faster, with the same durability as RabbitMQ classic queues: a machine crash can lose what was confirmed in the last interval. `sync = "group"` waits for fsync before every confirm, so a confirm survives a power loss; that costs throughput and about 1 ms of latency.

| Path | What |
| --- | --- |
| `wire/` | Blood package `arteria.wire`: frame codec |
| `broker/` | Blood package `arteria`: the broker binary |
| `deploy/arteria.toml` | Example config with every key and its default |
| `Dockerfile`, `.dockerignore` | Source-built container image for Docker Hub and its build exclusions |
| `deploy/Containerfile`, `deploy/container.toml` | Local host-built container image and its default config |
| `client/dotnet/` | F# client `Arteria.Client`, Wolverine transport `Arteria.Wolverine`, and their tests |
| `client/blood/` | Blood client `arteria.client` and its unit and live tests |
| `testdata/frames/` | Golden frames every codec must match byte for byte |

## Run

```sh
blood build arteria.main -o arteria
./arteria hash-token "$TOKEN"        # the sha256 for a [[token]] in arteria.toml
./arteria serve deploy/arteria.toml  # or $ARTERIA_CONFIG, else ./arteria.toml
```

`deploy/arteria.toml` lists every setting with its default. Without a `[[token]]`, every client is refused. There is no TLS yet; listen on localhost or a private network. SIGTERM or SIGINT stops the broker cleanly.

## Cluster

Several nodes can act as one broker ([`docs/cluster.md`](docs/cluster.md)). Each node owns the partitions that rendezvous hashing gives it; the node a client is connected to forwards publishes to their owner, or to the next node when the owner is unreachable, and runs the client's consumers on every node. Nodes share no state but topology, so the cluster keeps serving with any number of nodes down; messages stored on a down node wait for it.

Give every node the same `[cluster]` list and a `[[token]]` with `peer = true`, set `node` to its own id, and start each with the plain peer token in `ARTERIA_CLUSTER_TOKEN`:

```toml
[cluster]
node = "a"
[[cluster.nodes]]
id = "a"
addr = "10.0.0.1:5680"
[[cluster.nodes]]
id = "b"
addr = "10.0.0.2:5680"

[[token]]
name = "cluster"
sha256 = "..."                 # ./arteria hash-token "$ARTERIA_CLUSTER_TOKEN"
peer = true
```

```sh
ARTERIA_CLUSTER_TOKEN=... ./arteria serve a.toml
```

Peer links run on the client port without TLS: keep the nodes on a private network or WireGuard. Clients connect to any node. `deploy/cluster-local.sh` starts three nodes on this machine for development; `arteria ctl cluster` and the `arteria_cluster_*` metrics show each node's view of the others. With every node's admin address (`--admin a:5681,b:5681,c:5681` or `ARTERIA_ADMIN`), `arteria ctl` runs each command on every node and merges the answers ([`docs/admin.md`](docs/admin.md#arteria-ctl)).

## Operate

The broker logs one logfmt line per event on stderr (`ts=... level=info msg="client connected" arteria.conn.id=1 arteria.client.name=works-app arteria.token.name=app`): connections, refused clients, declares, dead letters, retention, snapshots and failures it survives. Each event name and canonical `arteria.*` attribute key is stable for JSON and OpenTelemetry export (`docs/otel-logging-plan.md`). Set `[log] format = "json"` for one OTel-shaped JSON object per line, and `level = "debug" | "info" | "warn" | "error"` to filter both output and `/api/logs` history; `otel` resource fields can be overridden with `OTEL_SERVICE_NAME` and `OTEL_RESOURCE_ATTRIBUTES`. Set `[log] otlp_endpoint = "http://127.0.0.1:4318"` (or `OTEL_EXPORTER_OTLP_LOGS_ENDPOINT` / `OTEL_EXPORTER_OTLP_ENDPOINT`, with `OTEL_EXPORTER_OTLP_HEADERS` and `OTEL_EXPORTER_OTLP_COMPRESSION=gzip`) to export logs as OTLP/HTTP JSON to a local OpenTelemetry Collector, Datadog Agent or Elastic Agent; export runs on a bounded background queue with `arteria_log_export_*` metrics and never blocks the broker loop. Only cleartext `http://` with an IP or `localhost` is accepted, so route SaaS intakes through a local collector/agent. Full format, event catalog, config reference and Datadog/Elastic collector recipes are in [`docs/logging.md`](docs/logging.md).

The admin HTTP server (`admin_listen`, default `127.0.0.1:5681`) serves `/health`, `/ready` and `/metrics` (Prometheus text) to anyone, and `/api/*` (including `/api/clients` and `/api/logs`) to tokens with `admin = true`. Full API, key bindings and container usage are in [`docs/admin.md`](docs/admin.md). `arteria ctl` uses it:

```sh
export ARTERIA_ADMIN=127.0.0.1:5681 ARTERIA_ADMIN_TOKEN=<admin token>
arteria ctl status                          # topics; subscriptions with lag, in flight, retrying, consumers, dead letters
arteria ctl clients                         # open client sessions and what they consume
arteria ctl cluster                         # cluster nodes, link state, forwarded messages, forward time, fallbacks
arteria ctl logs --count 100 --level warn   # recent structured log entries (or --grep TEXT, --event EVENT, --trace TRACE_ID)
arteria ctl peek PaymentConfirmed --count 5
arteria ctl dlq works-accounting            # pending dead letters with x-reason, x-attempts, x-topic
arteria ctl redrive works-accounting        # back to that subscription only (or --offset N for one)
arteria ctl purge works-accounting          # drop pending dead letters
arteria ctl snapshot                        # copy data_dir to backup_dir/arteria-<ms>, consistent
```

`arteria tui` is a full-screen terminal dashboard in the same binary, a client of the admin HTTP API like `ctl`: overview with messages/s graphs, topics and queues with per-item sparklines and selected charts, connected clients, logs, and a virtual command line that runs the `ctl` commands above (`Enter` runs, `Esc` leaves the console, `q` quits). It reads `ARTERIA_ADMIN` and `ARTERIA_ADMIN_TOKEN`, or `--admin ADDR:PORT --token TOKEN`.

Use it over SSH on the broker host (`ssh -t host arteria tui`), or from your workstation directly against the published admin port:

```sh
ARTERIA_ADMIN=127.0.0.1:5681 ARTERIA_ADMIN_TOKEN=<admin token> ./arteria tui
```

### Container

The root `Dockerfile` builds the binary and the image from source (Blood `0.0.23` by default; override with `--build-arg BLOOD_VERSION=...`) and runs it as the unprivileged `arteria` user with `/data` as a volume and a `/health` healthcheck on the admin port. The image ships no tokens. It can be built with `docker build -t arteria .` (or `podman build --format docker -t arteria .`, which keeps the healthcheck in the image) or pulled from Docker Hub as `liidtke/arteria` when published by the workflow in `.github/workflows/container.yml`.

For local development there is also the host-built `deploy/Containerfile`: build the binary on the host first, then copy it into the image. It shares `deploy/container.toml` and the same `/data` volume, admin port and environment overrides.

```sh
blood build arteria.main -o deploy/arteria
podman build -t arteria -f deploy/Containerfile deploy
```

```sh
docker run -d --name some-arteria -p 5680:5680 -p 127.0.0.1:5681:5681 \
  -v arteria-data:/data \
  -e ARTERIA_TOKEN=client-secret -e ARTERIA_ADMIN_TOKEN=admin-secret \
  arteria
```

For per-token ACLs, mount a full config over the image's `/etc/arteria/arteria.toml` instead of setting `ARTERIA_TOKEN`/`ARTERIA_ADMIN_TOKEN`:

```sh
docker run -d --name some-arteria -p 5680:5680 -p 127.0.0.1:5681:5681 \
  -v arteria-data:/data -v ./arteria.toml:/etc/arteria/arteria.toml:ro \
  arteria
```

Environment variables override the config file (`deploy/container.toml` in the image):

| Variable | Meaning |
| --- | --- |
| `ARTERIA_CONFIG` | Config path (in the image `/etc/arteria/arteria.toml`) |
| `ARTERIA_LISTEN` | Client `address:port` |
| `ARTERIA_ADMIN_LISTEN` | Admin HTTP `address:port`; empty disables it |
| `ARTERIA_DATA_DIR`, `ARTERIA_BACKUP_DIR` | Data and snapshot directories |
| `ARTERIA_SYNC`, `ARTERIA_SYNC_INTERVAL_MS` | `interval`, `group` or `off`, and its interval |
| `ARTERIA_LOG_FORMAT`, `ARTERIA_LOG_LEVEL` | `logfmt` or `json`; `debug`, `info`, `warn` or `error` |
| `ARTERIA_TOKEN` | Adds a plain client token (ignored when empty); name defaults to `client`, publish/consume to `*`, `declare = true` |
| `ARTERIA_TOKEN_NAME`, `ARTERIA_TOKEN_PUBLISH`, `ARTERIA_TOKEN_CONSUME`, `ARTERIA_TOKEN_DECLARE` | Name, comma-separated topic/subscription globs and `true`/`false` for `ARTERIA_TOKEN` |
| `ARTERIA_ADMIN_TOKEN` | Adds a plain admin token named `admin` for `/api/*`, `arteria ctl` and `arteria tui` |
| `ARTERIA_CLUSTER_TOKEN` | Plain peer token for `[cluster]` nodes |

To publish the image, create `liidtke/arteria` on Docker Hub and set the repository secrets `DOCKERHUB_USERNAME` and `DOCKERHUB_TOKEN`; `.github/workflows/container.yml` pushes `latest` from the default branch and version tags from `v*` tags.

The admin port has no TLS; publish it on `127.0.0.1` only or keep it on a private network. `ARTERIA_ADMIN_TOKEN` is also what `arteria ctl` and `arteria tui` read as their client token, so `ARTERIA_ADMIN=127.0.0.1:5681 ARTERIA_ADMIN_TOKEN=admin-secret arteria tui` works against the example above. The dashboard is client-side, so no SSH daemon or browser terminal is needed inside the container, and `ssh -t` to any host with the binary works the same way. If the admin listener is disabled, disable the healthcheck with `--no-healthcheck`.

## Test

```sh
blood test                                   # wire, broker and Blood client
cd client/dotnet && dotnet test              # F# client
```

Live tests run only when `ARTERIA_TEST` points at a running broker, with `ARTERIA_TEST_TOKEN` (default `secret`, the token in `deploy/arteria.toml`). The end-to-end test needs that token to consume `live-*`:

```sh
sed 's/consume = \["works-app"\]/consume = ["works-app", "live-*"]/' deploy/arteria.toml > /tmp/arteria.toml
./arteria serve /tmp/arteria.toml &
ARTERIA_TEST=127.0.0.1:5680 blood test broker/live_tests.blood
ARTERIA_TEST=127.0.0.1:5680 dotnet test client/dotnet
```

`ARTERIA_TEST_CLUSTER=host:port,host:port,...` runs the cluster live test: it publishes through the first node and consumes everything through the last.

After a deliberate protocol change, rewrite the golden frames with `ARTERIA_WRITE_GOLDEN=1 blood test wire/ -k golden`, then update the F# samples in `client/dotnet/Arteria.Client.Tests/WireTests.fs`.
