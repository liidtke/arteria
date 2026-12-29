# Arteria

**A tiny self-hosted message broker written in [Blood](https://github.com/anomalyco/blood).**
One binary, one TOML file and one data directory. Durable topics, fanout and competing consumers, retries and dead letters, with built-in admin tooling and a terminal dashboard.

![Arteria TUI overview](docs/screenshots/overview.png)

## Why Arteria?

- **Small and fast.** The broker binary is 1.9 MB and idles at about 3.7 MiB RSS. It uses a fraction of RabbitMQ's CPU and memory on the same workload ([benchmark](#benchmark)).
- **One file to run.** No exchange/queue wiring, plugins, Erlang VM or JVM. Five concepts: **topic**, **subscription**, **consumer**, **message**, **dead letter**.
- **Durable by default.** CRC-checked append-only segment logs, crash recovery, publisher confirms and configurable fsync policy (`interval` or `group`).
- **Safe delivery.** At-least-once delivery with credit-based backpressure, per-subscription retries with backoff, dead-letter topics, redrive and producer deduplication.
- **Fanout without extra storage.** Every subscription gets every message; consumers in the same subscription share the work. Use `shared` mode for throughput or `ordered` mode for per-partition ordering.
- **Operations included.** Admin HTTP API, Prometheus `/metrics`, structured logs with optional OTLP export, `arteria ctl`, `arteria tui` and consistent snapshots.
- **Bounded memory and safe disks.** Outbox byte high-water marks pause reading slow connections and peer links, and a free-disk watermark refuses publishes with `Full` and reports `/ready` as not ready.
- **Scale out when needed.** Optional shared-nothing cluster across several nodes ([`docs/cluster.md`](docs/cluster.md)).
- **Clients for Blood and .NET.** `arteria.client` in Blood and `Arteria.Client` + `Arteria.Wolverine` for F#/.NET.
- **Written in Blood.** The broker, wire codec and Blood client are all Blood packages; the toolchain version is pinned in [`workspace.blood`](workspace.blood).

## Quick start

### Prerequisites

- [Blood](https://github.com/anomalyco/blood/releases) toolchain **0.0.26**. Check with `blood --version`.
- Docker or Podman if you prefer the container image.

### Build and run

```sh
blood build arteria.main -o arteria

# Hash a client token for arteria.toml
./arteria hash-token "$TOKEN"

# Start the broker (or set ARTERIA_CONFIG, else it reads ./arteria.toml)
./arteria serve deploy/arteria.toml
```

[`deploy/arteria.toml`](deploy/arteria.toml) lists every setting with its default and comments. Without any `[[token]]`, every client is refused. There is no TLS yet: listen on localhost or a private network. `SIGTERM` or `SIGINT` stops the broker cleanly.

### Container

```sh
docker run -d --name some-arteria -p 5680:5680 -p 127.0.0.1:5681:5681 \
  -v arteria-data:/data \
  -e ARTERIA_TOKEN=client-secret -e ARTERIA_ADMIN_TOKEN=admin-secret \
  aldoliidtke/arteria
```

Or build from source:

```sh
docker build -t arteria .                       # or: podman build --format docker -t arteria .
podman build -t arteria -f deploy/Containerfile deploy   # host-built binary
```

For per-token ACLs, mount a config over `/etc/arteria/arteria.toml` instead of using `ARTERIA_TOKEN` / `ARTERIA_ADMIN_TOKEN`:

```sh
docker run -d --name some-arteria -p 5680:5680 -p 127.0.0.1:5681:5681 \
  -v arteria-data:/data -v ./arteria.toml:/etc/arteria/arteria.toml:ro \
  arteria
```

Environment variables override the config file ([`deploy/container.toml`](deploy/container.toml) in the image):

| Variable | Meaning |
| --- | --- |
| `ARTERIA_CONFIG` | Config path (default in the image: `/etc/arteria/arteria.toml`) |
| `ARTERIA_LISTEN` | Client `address:port` |
| `ARTERIA_ADMIN_LISTEN` | Admin HTTP `address:port`; empty disables it |
| `ARTERIA_DATA_DIR`, `ARTERIA_BACKUP_DIR` | Data and snapshot directories |
| `ARTERIA_SYNC`, `ARTERIA_SYNC_INTERVAL_MS` | `interval`, `group` or `off`, and its interval |
| `ARTERIA_LOG_FORMAT`, `ARTERIA_LOG_LEVEL` | `logfmt` or `json`; `debug`, `info`, `warn` or `error` |
| `ARTERIA_TOKEN` | Adds a plain client token (ignored when empty); name defaults to `client`, publish/consume to `*`, `declare = true` |
| `ARTERIA_TOKEN_NAME`, `ARTERIA_TOKEN_PUBLISH`, `ARTERIA_TOKEN_CONSUME`, `ARTERIA_TOKEN_DECLARE` | Name, comma-separated topic/subscription globs and `true`/`false` for `ARTERIA_TOKEN` |
| `ARTERIA_ADMIN_TOKEN` | Adds a plain admin token named `admin` for `/api/*`, `arteria ctl` and `arteria tui` |
| `ARTERIA_CLUSTER_TOKEN` | Plain peer token for `[cluster]` nodes |

The root [`Dockerfile`](Dockerfile) builds the binary from source (Blood 0.0.26 by default; override with `--build-arg BLOOD_VERSION=...`) and runs it as the unprivileged `arteria` user with `/data` as a volume and a `/health` healthcheck on the admin port. It ships no tokens. Once published by [`.github/workflows/container.yml`](.github/workflows/container.yml), it can also be pulled as `aldoliidtke/arteria` (`latest` from the default branch, version tags from `v*` tags; set repository secrets `DOCKERHUB_USERNAME` and `DOCKERHUB_TOKEN`).

The admin port has no TLS; publish it on `127.0.0.1` only or keep it on a private network. If you disable the admin listener, disable the healthcheck with `--no-healthcheck`.

## Core ideas

A subscription is a durable **consumer group**:

```text
topic PaymentConfirmed
  -> subscription works-app          -> Works.App instance 1  } one of them gets each message
                                     -> Works.App instance 2  }
  -> subscription works-accounting   -> Accounting instance 1    also gets every message
```

- **Fanout:** every subscription bound to a topic receives every message.
- **Competing consumers:** inside one subscription, each message goes to one consumer. Run more app instances with the same subscription name; they share the work.
- **Ordering:** `shared` mode (default) maximizes throughput. `ordered` mode keeps per-partition order, with the partition determined by `xxh64(key) % partitions`.
- **Retries and dead letters:** failed deliveries retry with backoff (`max_attempts` default 5), then go to `$dlq.<subscription>`. `NACK(dead)` dead-letters immediately.
- **Sync policies:** `interval` (default) confirms once written and fsyncs every 100 ms; `group` fsyncs before confirming; `off` is for tests and throwaway data. File flushes use `SyncMode.Ordered` (`fdatasync` on Linux, `F_BARRIERFSYNC` on macOS): on macOS that is cheaper than `SyncMode.Stable` (`F_FULLFSYNC`) but does not force the drive's own write cache, so a power loss can lose recent confirmed writes; use Linux or accept that trade-off when macOS power-loss durability matters.
- **Flow control:** consumers use credit windows; producers are bounded by `max_inflight`; every limit has an explicit config key.

## Use it

### Configuration

Minimal `arteria.toml`:

```toml
listen = "127.0.0.1:5680"
admin_listen = "127.0.0.1:5681"
data_dir = "data"
sync = "interval"

[[token]]
name = "works-app"
sha256 = "..."          # ./arteria hash-token "$TOKEN"
publish = ["*"]
consume = ["works-app"]
declare = true
```

Topics and subscriptions can be declared in `arteria.toml`, or by clients at run time with idempotent `DECLARE_TOPIC` / `DECLARE_SUBSCRIPTION`. See [`deploy/arteria.toml`](deploy/arteria.toml) for every key, defaults and commented examples.

### Blood client

[`client/blood`](client/blood/README.md) is the `arteria.client` package:

```blood
let cfg = arteria.client.Config {
    nodes: [arteria.client.Address.parse("127.0.0.1:5680")?],
    name: "works-app",
    token: token,
}
let client = arteria.client.Client.new(cfg)
client.declare_topic("PaymentConfirmed", 0)?
client.declare_subscription("works-accounting", ["PaymentConfirmed"])?

let outcome = client.publish(arteria.wire.Message {
    topic: "PaymentConfirmed",
    id,
    body: std.bytes.of_str(json),
})?

client.subscribe("works-accounting", 32)?
let next = client.next_delivery(.Some(1_000))?
arteria.client.Client.close(move client)
```

`Client` is linear and reconnecting: declarations and consumers replay after a reconnect, nodes in `Config.nodes` are tried in order with exponential backoff, and `publish_batch` pipelines confirmed publishes. Settle deliveries with `ack`, `nack` (retry or dead-letter) or `extend`.

### F# / .NET client

[`client/dotnet`](client/dotnet/README.md) contains `Arteria.Client` and the Wolverine 6.63 transport `Arteria.Wolverine`:

```fsharp
let client =
  new ArteriaClient(
    { ClientOptions.Default with
        connection = { ConnectionOptions.Default with host = "127.0.0.1"; port = 5680; name = "works-app"; token = token } })

do! client.StartAsync()
do! client.DeclareTopicAsync("PaymentConfirmed")
do! client.DeclareSubscriptionAsync("works-accounting", [ "PaymentConfirmed" ])
let! outcome = client.PublishAsync("PaymentConfirmed", body, key = "org-2")
do! client.SubscribeAsync("works-accounting", 32u, fun d -> task { ... })   // ack on success, retry on exception
```

With Wolverine, `UseArteria` replaces RabbitMQ routing: message types map to topics, each app gets a shared subscription, and handler failures are retried by the broker.

## Built with Blood

Arteria is a practical example of the new [Blood](https://github.com/anomalyco/blood) language: the broker (`broker/`), the frame codec (`wire/`) and the Blood client (`client/blood/`) are all Blood packages in one workspace.

```text
workspace.blood
Workspace {
    members: ["wire", "broker", "ctl", "tui", "client/blood"]
    toolchain: "0.0.26"
}
```

- **Packages:** `arteria.wire` (frame codec), `arteria` (broker, storage, delivery state, cluster, admin), `arteria.cli` (admin client and `ctl`), `arteria.dashboard` (`tui`), `arteria.client` (reconnecting client).
- **Day-to-day commands:**

```sh
blood test                              # all packages
blood check                             # type/ownership checks
blood lint                              # project lints
blood build arteria.main -o arteria     # broker binary
```

- **Why Blood fits:** explicit capabilities for file and network I/O, linear types for the client connection, deterministic single-threaded state, and a small native binary with no runtime to deploy.
- **Version pinning:** Blood is pre-alpha with no back-compat before 1.0, so Arteria pins toolchain `0.0.26` in `workspace.blood`. Upgrade deliberately.
- **Getting started with Blood:** install from the [Blood releases](https://github.com/anomalyco/blood/releases), run `blood --version`, then `blood guide` for the language and workflow. The repo's [`.kiro/skills/blood/`](.kiro/skills/blood/SKILL.md) skill documents the language rules used here.

## Operate it

The admin HTTP server listens on `admin_listen` (`127.0.0.1:5681` by default). `/health`, `/ready` and `/metrics` are open (`/ready` answers 503 while the disk-free alarm is active); `/api/*` requires a token with `admin = true`. Full reference: [`docs/admin.md`](docs/admin.md) and [`docs/logging.md`](docs/logging.md).

```sh
export ARTERIA_ADMIN=127.0.0.1:5681 ARTERIA_ADMIN_TOKEN=<admin token>
arteria ctl status                          # topics; subscriptions with lag, in-flight, retrying, consumers, dead letters
arteria ctl clients                         # open client sessions and what they consume
arteria ctl cluster                         # cluster nodes, link state, forwarded messages, forward time, fallbacks
arteria ctl logs --count 100 --level warn   # recent structured log entries (also --grep, --event, --trace)
arteria ctl peek PaymentConfirmed --count 5
arteria ctl dlq works-accounting            # pending dead letters with x-reason, x-attempts, x-topic
arteria ctl redrive works-accounting        # back to that subscription only (or --offset N for one)
arteria ctl purge works-accounting          # drop pending dead letters
arteria ctl snapshot                        # copy data_dir to backup_dir/arteria-<ms>, consistent
```

`arteria tui` is a full-screen terminal dashboard in the same binary (from the `tui/` package): overview with message-rate graphs, topics and queues with sparklines, connected clients, logs, and a command line that runs the `ctl` commands above (`Enter` runs, `Esc` leaves the console, `q` quits). Its one-second admin polling runs on a background worker, so keyboard input stays responsive while the broker answers slowly. It is a client of the admin API, so it works over SSH or against a container's published admin port:

```sh
ARTERIA_ADMIN=127.0.0.1:5681 ARTERIA_ADMIN_TOKEN=<admin token> ./arteria tui
# or: ./arteria tui --admin 127.0.0.1:5681 --token <admin token>
```

More screenshots: [queues](docs/screenshots/queues.png), [topics](docs/screenshots/topics.png), [clients](docs/screenshots/clients.png), [logs](docs/screenshots/logs.png), [console](docs/screenshots/console.png).

**Logging:** one logfmt line per event on stderr by default; set `[log] format = "json"` for OTel-shaped JSON, `level = ...` to filter, and `otlp_endpoint = "http://127.0.0.1:4318"` to export logs as OTLP/HTTP JSON to a local OpenTelemetry Collector, Datadog Agent or Elastic Agent. Export runs on a bounded background queue and never blocks the broker loop. Full event catalog and recipes: [`docs/logging.md`](docs/logging.md).

## Cluster

Several nodes can act as one broker ([`docs/cluster.md`](docs/cluster.md)). Each node owns the partitions assigned to it by rendezvous hashing; the node a client connects to forwards publishes to the owner (or to the next node if the owner is unreachable) and runs the client's consumers on every node. Nodes share no state but topology, so the cluster keeps serving with any number of nodes down; messages stored on a down node wait for it.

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

Peer links run on the client port without TLS: keep nodes on a private network or WireGuard. Clients connect to any node. [`deploy/cluster-local.sh`](deploy/cluster-local.sh) starts three nodes locally for development; `arteria ctl cluster` and the `arteria_cluster_*` metrics show each node's view of the others. With every node's admin address (`--admin a:5681,b:5681,c:5681` or `ARTERIA_ADMIN`), `arteria ctl` runs each command on every node and merges the answers ([`docs/admin.md`](docs/admin.md#arteria-ctl)).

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

## Project layout and docs

| Path | What |
| --- | --- |
| [`wire/`](wire/) | Blood package `arteria.wire`: frame codec |
| [`broker/`](broker/) | Blood package `arteria`: the broker binary, storage, delivery state, cluster, admin |
| [`ctl/`](ctl/) | Blood package `arteria.cli`: `arteria ctl` and the shared admin HTTP client |
| [`tui/`](tui/) | Blood package `arteria.dashboard`: `arteria tui` terminal dashboard |
| [`client/blood/`](client/blood/) | Blood client `arteria.client` and its unit and live tests |
| [`client/dotnet/`](client/dotnet/) | F# client `Arteria.Client`, Wolverine transport `Arteria.Wolverine`, and their tests |
| [`deploy/arteria.toml`](deploy/arteria.toml) | Example config with every key and its default |
| [`deploy/Containerfile`](deploy/Containerfile), [`deploy/container.toml`](deploy/container.toml) | Local host-built container image and its default config |
| [`testdata/frames/`](testdata/frames/) | Golden frames every codec must match byte for byte |
| [`bench/`](bench/) | Benchmark harness, method and results |

| Doc | What |
| --- | --- |
| [`docs/plan.md`](docs/plan.md) | Design, phases, decisions and status |
| [`docs/protocol.md`](docs/protocol.md) | Wire protocol byte layout |
| [`docs/cluster.md`](docs/cluster.md) | Cluster design and operations |
| [`docs/admin.md`](docs/admin.md) | Admin HTTP API, `ctl` and `tui` |
| [`docs/logging.md`](docs/logging.md) | Log formats, event catalog and OTLP export |

## Test

```sh
blood test                                   # all Blood packages
cd client/dotnet && dotnet test              # F# client
```

Default tests use small seed and trial counts for a quick loop. Set `ARTERIA_TEST_FULL=1` to run the full property and crash matrices (CI):

```sh
ARTERIA_TEST_FULL=1 blood test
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

## Status and limitations

The broker works: declares, confirmed publish, credit-based consume, ack/nack/extend, retries and dead letters, shared and ordered subscriptions, token permissions, cluster mode, structured logs, Prometheus metrics, admin API, `ctl`, `tui`, snapshots and containers. Both client libraries work against it.

Not yet done: collecting concurrent Blood publishes into shared frames and the `works.events` integration (phase 4).

Known boundaries:

- **No TLS yet** on the client or admin ports. Keep them on localhost or a private network (WireGuard or a TLS terminator).
- **At-least-once, not exactly-once.** Handlers should be idempotent; producer deduplication softens retries and outbox replays within its window.
- **`sync = "interval"`** can lose the last interval on a machine crash (power loss or kernel panic); a broker crash loses nothing. Use `sync = "group"` when every confirm must survive power loss.
- **No automatic replication/failover.** A node's stored messages stay on that node until it returns; use `arteria ctl snapshot` for backups.
- **Blood is pre-alpha** with no back-compat before 1.0. Arteria pins toolchain `0.0.26`.

## License

[MIT](LICENSE)
