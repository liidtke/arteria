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
- **Clients for Blood, F# and C#.** `arteria.client` for Blood, `Arteria.Client` + `Arteria.Wolverine` for F#, and `Arteria.Client.CSharp` + `Arteria.Wolverine.CSharp` for C# (same wire protocol and feature set).
- **Written in Blood.** The broker, wire codec and Blood client are all Blood packages; the toolchain version is pinned in [`workspace.blood`](workspace.blood).

## Quick start

### Prerequisites

- [Blood](https://github.com/anomalyco/blood/releases) toolchain **0.0.28**. Check with `blood --version`.
- Docker or Podman if you prefer the container image.

### Build and run

```sh
blood build arteria.main -o arteria

# Hash a client token for arteria.toml
./arteria hash-token "$TOKEN"

# Start the broker (or set ARTERIA_CONFIG, else it reads ./arteria.toml)
./arteria serve deploy/arteria.toml
```

[`deploy/arteria.toml`](deploy/arteria.toml) lists every setting with its default and comments. Without any `[[token]]`, every client is refused. Native TLS 1.3 is optional via `[tls]` (client/peer listener) and `[admin_tls]` (admin HTTP); leave it off to listen on localhost or a private network, or put an Envoy/stunnel TLS terminator in front ([`docs/tls.md`](docs/tls.md)). `SIGTERM` or `SIGINT` stops the broker cleanly.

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
| `ARTERIA_TLS_CERT`, `ARTERIA_TLS_KEY`, `ARTERIA_TLS_CA` | PEM certificate chain, key and peer trust roots for native TLS on the client/peer listener |
| `ARTERIA_ADMIN_TLS_CERT`, `ARTERIA_ADMIN_TLS_KEY` | PEM certificate chain and key for native TLS on the admin listener |
| `ARTERIA_TOKEN` | Adds a plain client token (ignored when empty); name defaults to `client`, publish/consume to `*`, `declare = true` |
| `ARTERIA_TOKEN_NAME`, `ARTERIA_TOKEN_PUBLISH`, `ARTERIA_TOKEN_CONSUME`, `ARTERIA_TOKEN_DECLARE` | Name, comma-separated topic/subscription globs and `true`/`false` for `ARTERIA_TOKEN` |
| `ARTERIA_ADMIN_TOKEN` | Adds a plain admin token named `admin` for `/api/*`, `arteria ctl` and `arteria tui` |
| `ARTERIA_CLUSTER_TOKEN` | Plain peer token for `[cluster]` nodes |

The root [`Dockerfile`](Dockerfile) builds the binary from source (Blood 0.0.28 by default; override with `--build-arg BLOOD_VERSION=...`) and runs it as the unprivileged `arteria` user with `/data` as a volume and a `/health` healthcheck on the admin port. It ships no tokens. Once published by [`.github/workflows/container.yml`](.github/workflows/container.yml), it can also be pulled as `aldoliidtke/arteria` (`latest` from the default branch, version tags from `v*` tags; set repository secrets `DOCKERHUB_USERNAME` and `DOCKERHUB_TOKEN`).

The admin port is plaintext by default; enable `[admin_tls]` for native TLS, or publish it on `127.0.0.1` only / keep it on a private network. If you disable the admin listener or enable `[admin_tls]`, disable the plaintext healthcheck with `--no-healthcheck` (or use an HTTPS probe).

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
- **Per-subscription control:** credit, retry policy, `shared`/`ordered` mode and dead-letter state belong to the subscription. One connection can consume several subscriptions at once, each with its own credit, so a busy message type can get a dedicated subscription with a larger or smaller window while other types share a default one (bind the default subscription to all types except that one). Subscriptions fan out: a topic bound to two subscriptions is delivered to both, which is useful only when two independent handlers should each get every message.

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
    // tls: true, tls_ca: "/etc/arteria/tls/ca.crt",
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

`Client` is linear and reconnecting: declarations and consumers replay after a reconnect, the starting node is chosen at random and the client rotates to the next node on `CLOSE(ShuttingDown)` or `CLOSE(Busy)`, nodes are tried with exponential backoff, and `publish_batch` pipelines confirmed publishes. `declare_topic_with` passes `max_bytes`, `max_age_ms` and the `min_age_ms` retention floor used for replay windows. Settle deliveries with `ack`, `nack` (retry or dead-letter) or `extend`. Set `tls = true` in `arteria.client.Config` for native TLS (with optional `tls_ca` and `tls_server_name`) and provide `tls.Unaudited` at the client's root; see [`docs/tls.md`](docs/tls.md).

### F# and C# clients

[`client/dotnet`](client/dotnet/README.md) contains feature-matched F# (`Arteria.Client`, `Arteria.Wolverine`) and C# (`Arteria.Client.CSharp`, `Arteria.Wolverine.CSharp`) clients, both with the Wolverine 6.63 transport and the same wire protocol:

F#:

```fsharp
let client =
  new ArteriaClient(
    { ClientOptions.Default with
        connection = { ConnectionOptions.Default with host = "127.0.0.1"; port = 5680; name = "works-app"; token = token } })

do! client.StartAsync()
do! client.DeclareTopicAsync("PaymentConfirmed")
do! client.DeclareSubscriptionAsync("works-accounting", [ "PaymentConfirmed" ])
let! outcome = client.PublishAsync("PaymentConfirmed", body, key = "org-2")
let! outcomes = client.PublishBatchAsync messages          // explicit ordered batch
do! client.SubscribeAsync("works-accounting", 32u, fun d -> task { ... })   // ack on success, retry on exception
```


C#:

```csharp
await using var client = new ArteriaClient(new ClientOptions
{
    Connection = new ConnectionOptions { Host = "127.0.0.1", Port = 5680, Name = "works-app", Token = token },
    Nodes = { "arteria-1:5680", "arteria-2:5680" },
});

await client.StartAsync();
await client.DeclareTopicAsync("PaymentConfirmed");
await client.DeclareSubscriptionAsync("works-accounting", new[] { "PaymentConfirmed" });
var outcome = await client.PublishAsync("PaymentConfirmed", body, key: "org-2");
await client.SubscribeAsync("works-accounting", 32, delivery =>
{
    // process delivery; return normally to ACK, throw for NACK retry/dead-letter
    return Task.CompletedTask;
});
```

With Wolverine, `UseArteria` replaces RabbitMQ routing (F# `opts.UseArteria(fun a -> ...)` or C# `opts.UseArteria(a => ...)`): message types map to topics, each app gets a shared subscription, and handler failures are retried by the broker. `AddSubscription` gives one message type its own subscription (and credit, mode and retry policy) in the same host; alternatively run a separate Wolverine host per subscription (`client/dotnet/README.md` covers both layouts).

## Built with Blood

Arteria is a practical example of the new [Blood](https://github.com/anomalyco/blood) language: the broker (`broker/`), the frame codec (`wire/`) and the Blood client (`client/blood/`) are all Blood packages in one workspace.

```text
workspace.blood
Workspace {
    members: ["wire", "broker", "ctl", "tui", "client/blood"]
    toolchain: "0.0.28"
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
- **Version pinning:** Blood is pre-alpha with no back-compat before 1.0, so Arteria pins toolchain `0.0.28` in `workspace.blood`. Upgrade deliberately.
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
arteria ctl replay works-accounting --from-ms 1766000000000   # rewind an idle subscription to replay retained records
arteria ctl replay works-accounting --earliest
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

Peer links run on the client port and use the same optional `[tls]` configuration (set `ca` to the trust bundle for node certificates); without TLS keep nodes on a private network or WireGuard. Clients connect to any node. [`deploy/cluster-local.sh`](deploy/cluster-local.sh) starts three nodes locally for development; `arteria ctl cluster` and the `arteria_cluster_*` metrics show each node's view of the others. With every node's admin address (`--admin a:5681,b:5681,c:5681` or `ARTERIA_ADMIN`), `arteria ctl` runs each command on every node and merges the answers ([`docs/admin.md`](docs/admin.md#arteria-ctl)).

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

### Arteria vs Kafka, limited to 6 CPUs and 2 GiB

The same harness also runs against Apache Kafka 4.4.0 (`apache/kafka:4.4.0`, single-node KRaft, one 6-partition durable topic per event topic, one consumer group per subscription, `acks=all`, no per-message fsync). Each broker's cgroup was limited to **6 CPUs and 2048 MiB of RAM**; neither broker reached the cap in this workload. Medians of 3 quick runs on the same machine; method, Kafka settings and full tables: [`bench/results/kafka-6cpu-2g/tables.md`](bench/results/kafka-6cpu-2g/tables.md) and [`bench/README.md`](bench/README.md#kafka-6-cpus-and-2-gib).

| | Arteria, group | Arteria, interval | Kafka |
| --- | ---: | ---: | ---: |
| Idle memory (RSS) | 7.1 MiB | 7.1 MiB | 367 MiB |
| Peak memory after a backlog | 11.8 MiB | 12.0 MiB | 583 MiB |
| CPU for 500 msg/s over 7 s | 0.32 s | 0.15 s | 2.71 s |
| Confirm p50 at 500 msg/s | 1.04 ms | 0.04 ms | 5.34 ms |
| CPU for a 10,000 message burst | 0.09 s | 0.06 s | 0.14 s |
| Burst publish rate | 76,052 msg/s | 165,933 msg/s | 31,566 msg/s |
| Backlog drain rate | 209,467 msg/s | 229,271 msg/s | 81,547 msg/s |
| Start to first connection | 9 ms | 17 ms | 1,491 ms |
| Binary or image | 3.3 MB | 3.3 MB | 460.4 MB |

Kafka's `acks=all` confirms after the log append without an fsync, like RabbitMQ classic queues and `arteria-interval`; compare it with `arteria-interval`. Arteria used 8x to 18x less CPU at steady 500 msg/s, stayed under 13 MiB RSS against Kafka's 367 to 583 MiB, and published 5x to 8x faster in bursts and backlog with `sync = "interval"`. Kafka's default 5 ms batching linger showed in confirm latency, and its idled image and startup cost 460 MB and 1.5 s against 3.3 MB and milliseconds.

### 3-node clusters on separate drives, 6 CPUs and 2 GiB per node

The harness can run three-node `arteria-cluster` and `kafka-cluster` setups with each node's data on a different drive. This run puts node `a` on the NVMe btrfs root, node `b` on `/media/Backup/podman-volume` (XFS SATA SSD) and node `c` on `/media/Storage/arteria-bench` (ext4 SATA HDD), with each node cgroup limited to **6 CPUs and 2048 MiB**. Both clusters use replication factor 1 (Kafka partitions spread over the three brokers without replicas) so the comparison is like-for-like with Arteria's partition ownership. Medians of 3 quick runs; full tables, drives and method: [`bench/README.md`](bench/README.md), [`bench/results/cluster-3-drives/tables.md`](bench/results/cluster-3-drives/tables.md).

| | Arteria interval (1) | Arteria cluster (3) | Kafka (1) | Kafka cluster (3) |
| --- | ---: | ---: | ---: | ---: |
| Idle memory (RSS, all nodes) | 7.3 MiB | 22.0 MiB | 366 MiB | 1,218 MiB |
| Peak memory after backlog | 12.0 MiB | 29.0 MiB | 576 MiB | 1,539 MiB |
| CPU for 500 msg/s over 7 s | 0.17 s | 0.29 s | 2.95 s | 5.14 s |
| Confirm p50 at 500 msg/s | 0.04 ms | 0.05 ms | 5.37 ms | 5.39 ms |
| CPU for a 10,000 message burst | 0.06 s | 0.14 s | 0.14 s | 0.24 s |
| Burst publish rate | 173,926 msg/s | 190,588 msg/s | 31,456 msg/s | 43,774 msg/s |
| Backlog publish rate | 286,473 msg/s | 209,024 msg/s | 44,292 msg/s | 44,344 msg/s |
| Backlog drain rate | 215,339 msg/s | 158,083 msg/s | 84,267 msg/s | 82,510 msg/s |
| Start to first connection | 9 ms | 359 ms | 1,502 ms | 3,529 ms |
| Binary or image | 3.3 MB | 3.3 MB | 460.4 MB | 460.4 MB |

The extra Arteria nodes cost about 1.7x steady CPU and 3x idle memory, made the burst 10% faster, and were about 27% slower on backlog publish and drain because deliveries cross peer links. Kafka's three brokers cost 1.7x steady CPU, 3.3x idle memory, 2.3x startup and 7x stop time; they improved burst publish by 39% and left drain about level. Against `kafka-cluster`, `arteria-cluster` used 18x less CPU at 500 msg/s, idled at 22 MiB against 1.22 GiB RSS, and published 4.4x to 4.7x faster in bursts and backlog. Even the clusters stayed below the 6 CPU / 2 GiB caps: peak summed CPU was 2.64 cores and peak summed RSS was 1.50 GiB.

## Project layout and docs

| Path | What |
| --- | --- |
| [`wire/`](wire/) | Blood package `arteria.wire`: frame codec |
| [`broker/`](broker/) | Blood package `arteria`: the broker binary, storage, delivery state, cluster, admin |
| [`ctl/`](ctl/) | Blood package `arteria.cli`: `arteria ctl` and the shared admin HTTP client |
| [`tui/`](tui/) | Blood package `arteria.dashboard`: `arteria tui` terminal dashboard |
| [`client/blood/`](client/blood/) | Blood client `arteria.client` and its unit and live tests |
| [`client/dotnet/`](client/dotnet/) | F# (`Arteria.Client`, `Arteria.Wolverine`) and C# (`Arteria.Client.CSharp`, `Arteria.Wolverine.CSharp`) clients and their tests |
| [`deploy/arteria.toml`](deploy/arteria.toml) | Example config with every key and its default |
| [`deploy/Containerfile`](deploy/Containerfile), [`deploy/container.toml`](deploy/container.toml) | Local host-built container image and its default config |
| [`testdata/frames/`](testdata/frames/) | Golden frames every codec must match byte for byte |
| [`bench/`](bench/) | Benchmark harness, method and results |

| Doc | What |
| --- | --- |
| [`docs/plan.md`](docs/plan.md) | Design, phases, decisions and status |
| [`docs/group-mode-plan.md`](docs/group-mode-plan.md) | Draft plan for `sync = "group"` optimizations (items 2–6) |
| [`docs/protocol.md`](docs/protocol.md) | Wire protocol byte layout |
| [`docs/tls.md`](docs/tls.md) | Native TLS configuration, clients and terminator pattern for AWS / multi-host deployments |
| [`docs/cluster.md`](docs/cluster.md) | Cluster design and operations |
| [`docs/admin.md`](docs/admin.md) | Admin HTTP API, `ctl` and `tui` |
| [`docs/logging.md`](docs/logging.md) | Log formats, event catalog and OTLP export |

## Test

```sh
blood test                                   # all Blood packages
cd client/dotnet && dotnet test              # F# + C# clients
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

For a native-TLS broker, set `ARTERIA_TEST=host:port` and `ARTERIA_TEST_TLS_CA=/path/ca.crt` (optionally `ARTERIA_TEST_TLS_SERVER_NAME`) when running the .NET live tests; see [`docs/tls.md`](docs/tls.md).

`ARTERIA_TEST_CLUSTER=host:port,host:port,...` runs the cluster live test: it publishes through the first node and consumes everything through the last.

After a deliberate protocol change, rewrite the golden frames with `ARTERIA_WRITE_GOLDEN=1 blood test wire/ -k golden`, then update the F# and C# samples in `client/dotnet/Arteria.Client.Tests/WireTests.fs` and `client/dotnet/Arteria.Client.CSharp.Tests/WireTests.cs`.

## Status and limitations

The broker works: declares, confirmed publish, credit-based consume, ack/nack/extend, retries and dead letters, shared and ordered subscriptions, token permissions, cluster mode, structured logs, Prometheus metrics, admin API, `ctl`, `tui`, snapshots and containers. All client libraries (Blood, F# and C#) work against it.

Not yet done: collecting concurrent Blood publishes into shared frames and the `works.events` integration (phase 4).

Known boundaries:

- **Native TLS is unaudited.** `[tls]`/`[admin_tls]` and the Blood/.NET client TLS options use Blood's pre-alpha `pkg/tls` package; keep ports on localhost/private networks or use a TLS terminator where that matters ([`docs/tls.md`](docs/tls.md)).
- **At-least-once, not exactly-once.** Handlers should be idempotent; producer deduplication softens retries and outbox replays within its window.
- **`sync = "interval"`** can lose the last interval on a machine crash (power loss or kernel panic); a broker crash loses nothing. Use `sync = "group"` when every confirm must survive power loss.
- **No automatic replication/failover.** A node's stored messages stay on that node until it returns; use `arteria ctl snapshot` for backups.
- **Blood is pre-alpha** with no back-compat before 1.0. Arteria pins toolchain `0.0.28`.

## License

[MIT](LICENSE)
