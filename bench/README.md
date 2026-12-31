# Arteria vs RabbitMQ and Kafka benchmark

This benchmark compares the CPU and memory that Arteria, RabbitMQ and Kafka use under the same messages and the same topic and subscription layout. It also reports throughput, confirm latency and disk writes, because they explain the CPU and memory numbers.

## What is compared

| Name | What it is |
| --- | --- |
| `arteria` | The broker binary with `sync = "group"`: a publish is confirmed after fsync. |
| `arteria-interval` | The same binary with its default `sync = "interval"`: a publish is confirmed once written, and written topics are fsynced every 100 ms. |
| `rabbitmq-classic` | `rabbitmq:management` in a podman container: durable fanout exchanges, durable classic queues, persistent messages, publisher confirms. |
| `kafka` | `apache/kafka:4.4.0` in a podman container: one durable Kafka topic per event topic (6 partitions, replication factor 1, `acks=all`), one consumer group per subscription, no per-message fsync (Kafka's default, like RabbitMQ classic and `arteria-interval`). |
| `arteria-cluster` | Three nodes of the same binary on this machine (`docs/cluster.md`), each with `sync = "interval"` and its own systemd scope/cgroup. Publisher `i` connects to node `i % 3` and consumer `i` to node `(i + 1) % 3`, so publishes go to their partition's owner over a peer link, and every consumer gathers deliveries from all three nodes. Compare it with `arteria-interval` for the cost of the forwarding hop. |
| `kafka-cluster` | Three `apache/kafka:4.4.0` KRaft brokers in podman containers, one per drive, client ports 25702/25704/25706 and controller ports 25703/25705/25707. Topics still use replication factor 1 (like Arteria's partition ownership) and partitions spread over all three brokers; internal `__consumer_offsets`/`__transaction_state` use replication factor 3. Clients bootstrap to all three brokers. Compare it with `kafka` for the cost of a three-node cluster. |

Arteria runs in systemd user scopes and RabbitMQ and Kafka in podman containers, so every broker/node has a cgroup. By default each broker/node cgroup is limited to **6 CPUs and 2048 MiB of memory** (`--cpus` and `--memory-mb`; pass `0` to disable): Arteria gets `CPUQuota=600%` and `MemoryMax=2048M` on each scope, containers get `--cpus 6 --memory 2048m --memory-swap 2048m`. The bench client runs outside those cgroups. All brokers get the same client process, the same token and data directories that are never tmpfs.

### Clusters on separate drives

`--cluster-drives dirA,dirB,dirC` gives the three cluster nodes one host data root each; the default repeats `--data` three times. For `arteria-cluster`, node `a`/`b`/`c` stores its data in `<dir>/arteria-cluster/<node>`; for `kafka-cluster`, broker `1`/`2`/`3` bind-mounts `<dir>/kafka-cluster/node-<n>` as `/var/lib/kafka/data`. The sampler sums CPU, RSS and cgroup I/O over all three node cgroups and the device counters over every distinct drive. This lets a cluster put one node per physical disk, for example:

```sh
--cluster-drives /home/aldo/.cache/arteria-bench/data,/media/Backup/podman-volume,/media/Storage/arteria-bench
```

The bench cleans each node's data directory after its run (`podman unshare rm -rf` for container-written files) and records each node's path, filesystem and device in `results.json` and `tables.md`.

`arteria` and RabbitMQ classic queues and Kafka do not have the same durability. `arteria` fsyncs before it confirms, so it pays about one device flush per message at low rates, and a confirm survives a power loss. RabbitMQ classic queues confirm once the message is written, without a flush ([RabbitMQ: how are the messages stored](https://www.rabbitmq.com/blog/2025/01/17/how-are-the-messages-stored)); they made 0 to 2 flushes per scenario here. Kafka with `acks=all` and replication factor 1 confirms once the leader has appended the record to its log, without an fsync by default. `arteria-interval` makes the same trade as RabbitMQ and Kafka: a machine crash can lose what was confirmed in the last 100 ms (or what the OS page cache had not flushed), a broker crash loses nothing. Compare publish rate and latency between `arteria-interval`, `rabbitmq-classic` and `kafka`.

### Kafka configuration

- Single-node KRaft broker on the host network (client port 25692, controller port 25693) with data in a podman volume. `kafka-cluster` is three combined broker+controller containers (`node.id` 1, 2, 3) with the same `CLUSTER_ID`, a three-voter `controller.quorum.voters`, and each container's data bind-mounted from its cluster drive. Topics are created explicitly with 6 partitions and replication factor 1; auto-topic creation is off; `group.initial.rebalance.delay.ms=0`; the offsets and transaction-state topics use 6 partitions (replication factor 1 on the single broker, 3 in the cluster).
- Each event topic is one Kafka topic. Each subscription is a consumer group subscribed to the topics it is bound to; consumers in a group share partitions, and every group gets every message. An offline subscription catches up from its committed offsets with `auto.offset.reset=earliest`.
- Producer: `acks=all`, `enable.idempotence=false`, `linger.ms=5` (librdkafka's defaults except `acks=all`), the same 256-message unconfirmed window and 6 message headers as the other brokers. Idempotence is off because it adds a broker-side producer-id handshake per producer in librdkafka; with it on, the short burst scenarios were dominated by that fixed cost rather than broker throughput.
- Consumer: one `StoreOffset` per delivered message (ack after the handler), manual commit on partition revocation and dispose (so rebalances do not redeliver consumed records), `heartbeat.interval.ms=100` and `fetch.wait.max.ms=50` so the benchmark's short-lived groups rebalance in about 50 ms instead of seconds. `arteria` and RabbitMQ consumers use the same immediate-ack pattern.

## The mixed workload

One layout and one set of messages, the same for every broker. On Arteria a 6-partition topic and a subscription; on RabbitMQ a fanout exchange per topic and a queue per subscription; on Kafka one topic with 6 partitions and a consumer group per subscription.

| Topic | Published on | Subscription | Body (JSON) | Steady share |
| --- | --- | --- | --- | --- |
| `evt-tiny` | `pub-a` | `sub-a` | a few bytes | 40% |
| `evt-large` | `pub-a` | `sub-b` | 0.5 to 1.5 KB | 40% |
| `evt-small` | `pub-a` | `sub-b` | about 150 B | 4% |
| `evt-orphan` | `pub-a` | none | about 280 B | 10% |
| `evt-micro` | `pub-b` | `sub-a` | about 80 B | 3% |
| `evt-batch` | `pub-a` | `sub-b` | 1 to 4 KB | 3% |

- Two publishing connections (`pub-a`, `pub-b`), each with up to 256 unconfirmed messages.
- Two consumers per subscription while they run.
- Every message has a unique id and six headers.
- The messages average 400 to 410 B.

The mix, the sizes and the rates are assumptions that stand for a small event-driven system: frequent tiny notifications, a few large records and a topic nobody consumes. Change them in `Bench/Mixed.fs` and `mixedScenarios` in `Bench/Program.fs`.

### Scenarios

| Scenario | What it does |
| --- | --- |
| `mixed-steady` | 500 messages per second for 30 s at `--scale 1`, with the mix above. |
| `mixed-burst` | 40,000 messages at `--scale 1` as fast as the broker confirms: a tiny message for each of 20,000 ids, each followed by a large one. |
| `mixed-backlog` | The same burst while `sub-b` has no consumer, then four consumers drain its backlog. |
| `mixed-warmup` | A short burst that warms up the bench client. It is not part of the conclusions. |

Each broker also gets idle phases (before the scenarios, after them and after a restart on the data left behind), plus startup time, stop time, binary or image size and data on disk.

The older synthetic scenarios (1 KiB and 16 KiB payloads, up to 1,000,000 messages) are still there: `--suite synthetic` runs only those, `--suite all` runs both.

## What is measured

A sampler reads each broker every 200 ms; on a cluster it sums the three node cgroups and the distinct data drives.

- **CPU:** `utime + stime` of every process in the broker's cgroup(s), so RabbitMQ's `beam.smp`, `epmd` and helpers all count. The tables show CPU seconds, average cores, and CPU seconds per 100,000 messages. The cgroup's `cpu.stat` is recorded as a cross-check.
- **Memory:** RSS summed over the broker's processes at the start of a phase, at its peak, at its end and after the settle pause. The cgroup's anonymous memory peak is in `results.json`.
- **Disk:** bytes written by the broker per message, and device flush requests for the whole disk(s) during the phase.
- **Client CPU:** the bench client's own CPU, to show when the client rather than the broker was the limit.

Latency is the time from publish to the broker's confirm. Bodies are JSON without a timestamp, so end-to-end latency is not measured.

## How to run

Prerequisites: the broker binary at `~/.cache/arteria-bench/arteria` (`blood build arteria.main -o ~/.cache/arteria-bench/arteria`), podman with the RabbitMQ and Kafka images (`podman pull docker.io/library/rabbitmq:management docker.io/apache/kafka:4.4.0`), and the .NET SDK.

```sh
bench/run.sh --suite mixed --scale 0.25 --idle 2 --settle 1000   # about 1 minute per broker
bench/run.sh --suite mixed                                       # full length, about 5 minutes
bench/run.sh --suite mixed --runs 3                              # three passes, tables show medians and ranges
bench/run.sh --brokers arteria                                   # one broker only (arteria, arteria-interval, arteria-cluster, rabbitmq-classic, kafka or kafka-cluster)
bench/run.sh --brokers arteria-interval,arteria-cluster --results results/cluster   # one node against three
bench/run.sh --suite mixed --scale 0.25 --idle 2 --settle 1000 --runs 3 \
  --brokers arteria,arteria-interval,kafka --results results/kafka-6cpu-2g   # Kafka comparison under 6 CPUs/2 GiB
bench/run.sh --suite mixed --scale 0.25 --idle 2 --settle 1000 --runs 3 \
  --brokers arteria,arteria-interval,arteria-cluster,kafka,kafka-cluster \
  --cluster-drives /home/aldo/.cache/arteria-bench/data,/media/Backup/podman-volume,/media/Storage/arteria-bench \
  --results results/cluster-3-drives   # single nodes against 3-node clusters on separate drives
bench/run.sh --cpus 0 --memory-mb 0                              # disable per-broker/node cgroup limits
```

`--scale` shrinks the message counts and the steady duration, `--idle` is the length of the idle phases in seconds (default 10), `--settle` is the pause after each phase in milliseconds (default 5000), `--cpus`/`--memory-mb` set each broker/node cgroup limits (defaults 6 and 2048; `0` disables them), and `--cluster-drives` sets the three cluster node data roots.

`run.sh` removes its own containers, volumes, systemd scopes and data directories when it ends. It does not touch `some-rabbit` or `some-arteria`: the bench uses its own ports (Arteria 25680-25682, RabbitMQ 25672, Kafka 25692/25693, Kafka cluster 25702-25707) and container names.

Results go to `bench/results/`, or to `--results DIR` (relative to `bench/`):

| File | Content |
| --- | --- |
| `tables.md` | The tables, one section per scenario and phase |
| `results.json`, `phases.csv` | Every number of every phase |
| `samples-<broker>-<run>.csv` | The 200 ms samples, for plotting |

Run it on an otherwise idle machine. Two runs at once, or other heavy work, change the CPU and memory numbers.

## Results

Three quick runs (`--suite mixed --scale 0.25 --idle 2 --settle 1000 --runs 3`, 4.5 minutes in total) on 2026-12-25: AMD Ryzen 9 9900X (24 threads), 60 GiB RAM, NVMe with btrfs, RabbitMQ 4.3.5 (`rabbitmq:management` image of 2026-08-18), Arteria built from the checkout after `21795a0` with parallel fsyncs and `sync = "interval"`. Cells are medians of the three runs. The full tables, with ranges, are in `results/tables.md`. (This run and the cluster run below predate the default 6 CPU / 2 GiB broker cgroup limits; no CPU or memory quota was applied to them.)

| | arteria | arteria-interval | rabbitmq-classic |
| --- | ---: | ---: | ---: |
| **Idle** | | | |
| RSS (MiB) | 3.7 | 3.7 | 207 |
| Threads | 1 | 1 | 69 |
| **Steady, 500 msg/s for 7 s (3,500 messages)** | | | |
| Broker CPU (s) | 0.33 | 0.18 | 0.96 |
| RSS peak (MiB) | 6.0 | 5.7 | 198 |
| Confirm p50 / p99 (ms) | 1.05 / 2.07 | 0.04 / 1.06 | 0.18 / 0.33 |
| Block writes per message (KB) | 86 | 3.0 | 0.01 |
| Device flushes | 3,533 | 110 | 1 |
| **Burst, 10,000 messages** | | | |
| Broker CPU (s) | 0.08 | 0.06 | 0.54 |
| Average cores | 0.51 | 0.90 | 5.40 |
| Published msg/s | 60,627 | 146,664 | 99,941 |
| Confirm p50 / p99 (ms) | 3.85 / 5.80 | 1.61 / 2.87 | 2.39 / 4.29 |
| RSS peak (MiB) | 9.3 | 8.7 | 191 |
| **Backlog: 10,000 published with one subscription offline, then 5,000 drained** | | | |
| Published msg/s | 68,809 | 215,627 | 107,364 |
| RSS peak after the drain (MiB) | 13.4 | 12.8 | 228 |
| Drain CPU (s) | 0.02 | 0.02 | 0.14 |
| Drain rate (msg/s) | 237,123 | 233,761 | 109,376 |
| **Footprint** | | | |
| Binary or image (MB) | 1.9 | 1.9 | 256.6 |
| Start to first connection (ms) | 9 | 16 | 1,147 |
| Start on existing data (ms) | 17 | 17 | 1,563 |
| Stop (ms) | 8 | 8 | 1,221 |

What the runs show:

- **CPU and memory.** Arteria used a third of RabbitMQ's CPU in the steady scenario (a fifth with `interval`) and a seventh to a ninth in the burst, where RabbitMQ averaged 5.4 cores. Arteria stayed under 14 MiB; RabbitMQ idled at 207 MiB with 69 threads. Arteria has one thread at start; the fsync pool adds a few once the first batch writes to more than one file.
- **Publish rate and latency at the same durability.** `arteria-interval` published the burst at 146,664 msg/s against 99,941 for RabbitMQ, and the backlog at 215,627 against 107,364, with lower confirm latency in both. In the steady scenario its p50 was 0.04 ms against 0.18 ms, but its p99 was 1.06 ms against 0.33 ms: publishes that arrive while the loop runs the 100 ms fsync or the 200 ms journal sync wait for it.
- **The cost of fsync before confirm.** `arteria` confirmed at 1.05 ms p50 in the steady scenario and published the burst at 60,627 msg/s. Each round waits for one device flush (about 1 ms here); the files a round wrote are flushed at the same time, so a round costs about one flush however many topics it touched.
- **Disk.** In the steady scenario `arteria` wrote about 86 KB of block I/O per message, one device flush per message: btrfs writes its log tree on every fsync. `arteria-interval` wrote 3 KB per message with 110 flushes in 7 s. RabbitMQ wrote almost nothing to disk, because messages acked before their batch is written are never written.
- **Variance.** An earlier single run of `arteria` gave 14,755 msg/s in the burst, with a confirm p50 of 16.8 ms; the same binary gave 42,000 in five later runs. That run hit slow flushes on the disk. Use `--runs 3` before relying on a number.

## Cluster (2026-12-26, single drive, uncapped)

Three quick runs of one node against a three-node cluster on the same machine (`--suite mixed --scale 0.25 --idle 2 --settle 1000 --runs 3 --brokers arteria-interval,arteria-cluster --results results/cluster`, under 3 minutes) on 2026-12-26, same machine as above, Arteria built from the checkout after `9219683`. Both use `sync = "interval"`. Cells are medians; full tables in `results/cluster/tables.md`. (This older run put all three nodes on one data directory and predates the per-node cgroup limits and separate-drive cluster run below.)

| | arteria-interval (1 node) | arteria-cluster (3 nodes) |
| --- | ---: | ---: |
| Idle RSS, all nodes (MiB) | 4.6 | 18.1 |
| **Steady, 500 msg/s for 7 s** | | |
| Broker CPU (s) | 0.19 | 0.37 |
| Confirm p50 / p99 (ms) | 0.04 / 1.08 | 0.06 / 1.17 |
| **Burst, 10,000 messages** | | |
| Published msg/s | 143,873 | 176,606 |
| Confirm p50 / p99 (ms) | 1.65 / 3.25 | 1.27 / 2.90 |
| Broker CPU (s) | 0.07 | 0.12 |
| Average cores | 1.00 | 2.13 |
| **Backlog: 10,000 published with one subscription offline, then 5,000 drained** | | |
| Published msg/s | 212,873 | 208,369 |
| Drain rate (msg/s) | 244,545 | 227,942 |
| RSS peak after the drain, all nodes (MiB) | 14.0 | 31.6 |

- **The forwarding hop** costs CPU, not latency, on loopback: the cluster spent about twice the CPU for the same messages (0.37 s against 0.19 s at 500 msg/s), because a forwarded publish is decoded, routed and encoded again, and each delivery crosses a peer link to the consumer's node. The steady confirm p50 went from 0.04 to 0.06 ms.
- **Throughput.** Three nodes are three event loops, so the burst published 23% faster on 2.1 cores. The backlog and the drain, where one subscription's consumers gather from every node through peer consumers, were within 7% of one node.
- **Memory** is about 6 MiB per node at rest and stayed under 32 MiB for the three.
- This measures the hop on one machine. On a real network each forwarded publish and delivery adds a round trip between nodes; `arteria_cluster_forward_seconds` shows it per peer.

## Kafka, 6 CPUs and 2 GiB

Three quick runs on 2026-12-29/30: `bench/run.sh --suite mixed --scale 0.25 --idle 2 --settle 1000 --runs 3 --brokers arteria,arteria-interval,kafka --results results/kafka-6cpu-2g`, on the same machine (AMD Ryzen 9 9900X, 60 GiB RAM, NVMe with btrfs), Kafka 4.4.0 (`apache/kafka:4.4.0` image of 2026-10-07), Arteria built from checkout `0.0.2-6-g1835a1e-dirty`. Each broker's cgroup was limited to 6 CPUs and 2048 MiB (enforced on the systemd scope for Arteria and with `--cpus 6 --memory 2048m --memory-swap 2048m` on the containers). Cells are medians of the three runs; full tables with ranges are in `results/kafka-6cpu-2g/tables.md`.

| | arteria | arteria-interval | kafka |
| --- | ---: | ---: | ---: |
| **Idle** | | | |
| RSS (MiB) | 7.1 | 7.1 | 366.8 |
| Threads | 3 | 3 | 109 |
| **Steady, 500 msg/s for 7 s (3,500 messages)** | | | |
| Broker CPU (s) | 0.32 | 0.15 | 2.71 |
| Broker CPU-s per 100k msgs | 9.14 | 4.29 | 77.43 |
| Confirm p50 / p99 (ms) | 1.04 / 1.61 | 0.04 / 0.10 | 5.34 / 6.25 |
| RSS peak (MiB) | 9.3 | 9.4 | 531.6 |
| **Burst, 10,000 messages** | | | |
| Published msg/s | 76,052 | 165,933 | 31,566 |
| Broker CPU (s) | 0.09 | 0.06 | 0.14 |
| Broker CPU-s per 100k msgs | 0.90 | 0.60 | 1.40 |
| Confirm p50 / p99 (ms) | 2.75 / 13.57 | 1.43 / 1.79 | 5.47 / 101.29 |
| RSS peak (MiB) | 11.1 | 11.1 | 552.6 |
| **Backlog: 10,000 published with sub-b offline, then 5,000 drained** | | | |
| Published msg/s | 92,952 | 243,034 | 31,766 |
| Drain rate (msg/s) | 209,467 | 229,271 | 81,547 |
| Drain CPU (s) | 0.02 | 0.02 | 0.03 |
| RSS peak after backlog (MiB) | 11.8 | 12.0 | 583.4 |
| **Footprint** | | | |
| Binary or image (MB) | 3.3 | 3.3 | 460.4 |
| Start to first connection (ms) | 9 | 17 | 1,491 |
| Start on existing data (ms) | 26 | 26 | 1,582 |
| Stop (ms) | 36 | 27 | 1,054 |
| Data on disk, allocated (MiB) | 16.2 | 16.2 | 15.3 |

What the runs show:

- **The 6 CPU / 2 GiB limits were enforced but not reached by either broker on this workload.** The highest average CPU in any phase was 1.0 core (`arteria-interval` burst) and Kafka stayed near 0.4 core; the highest RSS was 585 MiB (Kafka). Arteria's peak average was 0.58 core in the burst. Under a heavier or longer workload the caps would start to bind.
- **CPU and memory.** At steady 500 msg/s Kafka spent 2.71 s of CPU against 0.32 s for `arteria` and 0.15 s for `arteria-interval` (77.4 vs 9.1/4.3 CPU-s per 100k messages). In the 10,000-message burst Kafka used 0.14 s against 0.09/0.06 s (1.4 vs 0.9/0.6 CPU-s per 100k messages). Kafka idled at 367 MiB RSS with 109 threads; Arteria idled at 7 MiB with 3 threads. Kafka peaked at 585 MiB RSS, Arteria at 13 MiB.
- **Throughput, like durability.** Kafka's `acks=all` confirms after the append without an fsync, the same durability trade as `arteria-interval` and RabbitMQ classic; compare Kafka with `arteria-interval`. `arteria-interval` published the burst at 165,933 msg/s against Kafka's 31,566 (5.3x), the backlog at 243,034 against 31,766 (7.6x) and drained at 229,271 against 81,547 (2.8x). Even `arteria` with fsync before every group confirm published the burst 2.4x and the backlog 2.9x faster than Kafka.
- **Latency.** Kafka's steady confirm p50 was 5.34 ms against 0.04 ms for `arteria-interval` and 1.04 ms for `arteria`; the 5 ms is librdkafka's batching `linger.ms` default. In bursts Kafka's p99 reached 101 ms in two of three runs (p50 5.47 ms), while `arteria-interval`'s p99 was 1.79 ms. There is no tail wait for Kafka's log fsync because it does not fsync per message.
- **Footprint.** Kafka's image is 460 MB against Arteria's 3.3 MB binary; Kafka started in 1.49 s and stopped in 1.05 s, Arteria in 9 to 17 ms and 27 to 36 ms. On disk Kafka's allocated space after the runs (15.3 MiB) was close to Arteria's (16.2 MiB); Kafka's apparent size was 1.75 GiB because of sparse log/segment files.
- **Consumer startup.** The first Kafka consumer group after broker start takes about 3 s to become ready; the bench's `mixed-warmup` phase absorbs that (it is excluded from the conclusions). Later group joins took about 50 ms with the benchmark consumer settings above. The backlog drain rate includes those ~50 ms of group setup; the drain itself consumed 5,000 messages in about 0.06 s on the fast runs.

## 3-node clusters on separate drives (6 CPUs / 2 GiB per node)

Three quick runs on 2026-12-30: `bench/run.sh --suite mixed --scale 0.25 --idle 2 --settle 1000 --runs 3 --brokers arteria,arteria-interval,arteria-cluster,kafka,kafka-cluster --cluster-drives /home/aldo/.cache/arteria-bench/data,/media/Backup/podman-volume,/media/Storage/arteria-bench --results results/cluster-3-drives`, on the same machine (AMD Ryzen 9 9900X, 60 GiB RAM), Arteria binary from checkout `0.0.2-6-g1835a1e-dirty` and Kafka 4.4.0. Each cluster node/data root is on a different physical drive:

- node `a` / broker 1: `/home/aldo/.cache/arteria-bench/data` on NVMe (`nvme0n1p2`, btrfs)
- node `b` / broker 2: `/media/Backup/podman-volume` on SATA SSD (`sdb1`, xfs)
- node `c` / broker 3: `/media/Storage/arteria-bench` on SATA HDD (`sdc1`, ext4)

Every cluster node has its own systemd scope or container cgroup, each limited to 6 CPUs and 2048 MiB (`--cpus 6 --memory 2048m` / `CPUQuota=600%` + `MemoryMax=2048M`). The sampler sums the three node cgroups and the three data drives. Cells are medians of the three runs; full tables with ranges and drive details are in `results/cluster-3-drives/tables.md`.

| | arteria-interval (1) | arteria-cluster (3) | kafka (1) | kafka-cluster (3) |
| --- | ---: | ---: | ---: | ---: |
| **Idle** | | | | |
| RSS, all nodes (MiB) | 7.3 | 22.0 | 366.3 | 1,217.8 |
| Threads | 3 | 9 | 110 | 327 |
| **Steady, 500 msg/s for 7 s** | | | | |
| Broker CPU (s) | 0.17 | 0.29 | 2.95 | 5.14 |
| Confirm p50 / p99 (ms) | 0.04 / 0.11 | 0.05 / 0.15 | 5.37 / 6.24 | 5.39 / 6.32 |
| RSS peak, all nodes (MiB) | 9.6 | 25.2 | 521.9 | 1,493.1 |
| **Burst, 10,000 messages** | | | | |
| Published msg/s | 173,926 | 190,588 | 31,456 | 43,774 |
| Broker CPU (s) | 0.06 | 0.14 | 0.14 | 0.24 |
| Broker CPU-s per 100k msgs | 0.60 | 1.40 | 1.40 | 2.40 |
| Confirm p50 / p99 (ms) | 1.39 / 1.89 | 1.24 / 1.96 | 5.46 / 101.31 | 5.51 / 6.70 |
| RSS peak, all nodes (MiB) | 11.2 | 27.6 | 542.4 | 1,524.2 |
| **Backlog: 10,000 published with sub-b offline, then 5,000 drained** | | | | |
| Published msg/s | 286,473 | 209,024 | 44,292 | 44,344 |
| Drain rate (msg/s) | 215,339 | 158,083 | 84,267 | 82,510 |
| Drain CPU (s) | 0.02 | 0.08 | 0.02 | 0.05 |
| RSS peak after the backlog, all nodes (MiB) | 12.0 | 29.0 | 575.5 | 1,538.6 |
| **Footprint** | | | | |
| Binary or image (MB) | 3.3 | 3.3 | 460.4 | 460.4 |
| Start to first connection (ms) | 9 | 359 | 1,502 | 3,529 |
| Start on existing data (ms) | 28 | 156 | 1,523 | 3,572 |
| Stop (ms) | 40 | 31 | 989 | 7,068 |
| Data on disk, allocated (MiB) | 16.2 | 20.6 | 15.0 | 17.9 |

What the runs show:

- **Cluster overhead, Arteria.** Three `arteria-cluster` nodes cost about 1.7x the steady CPU of one node (0.29 s against 0.17 s at 500 msg/s), about 2.3x CPU per message in bursts (1.40 vs 0.60 CPU-s/100k), and 3x idle memory (22 MiB vs 7.3 MiB). The extra nodes did make the burst 10% faster (190,588 vs 173,926 msg/s), but the backlog publish and drain, where one subscription gathers every partition from all nodes through peer links, were about 27% slower (209,024 vs 286,473 and 158,083 vs 215,339 msg/s). Confirm p50 stayed at 0.05 ms and startup took 359 ms for the three nodes.
- **Cluster overhead, Kafka.** Three Kafka brokers cost 1.74x the steady CPU of one broker (5.14 s against 2.95 s), 1.7x CPU per burst message (2.40 vs 1.40 CPU-s/100k), and 3.3x idle RSS (1,218 vs 366 MiB; 327 threads). Throughput improved on the burst (43,774 vs 31,456 msg/s, +39%) and backlog publish (44,344 vs 44,292) and stayed level on the drain (82,510 vs 84,267). Startup grew from 1.5 s to 3.5 s, stop from 1.0 s to 7.1 s, and allocated disk from 15.0 to 17.9 MiB. The first group in `mixed-warmup` also creates the 6-partition internal offsets/transaction topics across three brokers, which is why that warmup phase has a multi-second p99; it is excluded from the conclusions.
- **Arteria cluster against Kafka cluster.** At 500 msg/s `arteria-cluster` used 0.29 s CPU against 5.14 s (18x less), idled at 22 MiB against 1.22 GiB RSS (55x less), and had confirm p50/p99 0.05/0.15 ms against 5.39/6.32 ms. On the burst it published 190,588 msg/s against 43,774 (4.4x), on the backlog publish 209,024 against 44,344 (4.7x), and drained 158,083 against 82,510 (1.9x). Both `arteria-cluster` and `kafka-cluster` kept replication factor 1, so the comparison is like-for-like for durability; Kafka's partitions spread over three brokers without replicas while Arteria's partitions are owned by one node each.
- **Limits and drives.** Even the three-node cluster did not approach the per-node 6 CPU / 2 GiB caps: the highest summed average was 2.64 cores (`arteria-cluster` burst) and the highest summed RSS was 1.50 GiB (`kafka-cluster`). The drive layout is deliberately heterogeneous (NVMe btrfs, SATA SSD xfs, SATA HDD ext4); the XFS and HDD nodes contribute the slower fsync/read path, and the disk-flush column in the full tables sums all three drives.

### Why `arteria-cluster` backlog publish and drain are slower than one node

In this run `arteria-cluster` published the backlog at 209,024 msg/s versus 286,473 for a single session (`-27%`) and drained it at 158,083 versus 215,339 msg/s (`-27%`), even though the burst was 10% faster on the cluster (190,588 vs 173,926). The reasons are the cost of the cluster data path, which the backlog exercises most heavily, plus the heterogeneous drives:

- **Every forwarded publish is handled twice.** In a cluster an unkeyed message's partition is chosen by `xxh64(id) % partitions` and the partition has one owner node (rendezvous hashing, `docs/cluster.md` §3.1-3.2). The entry node calls its local broker directly for local partitions, but for the other roughly two-thirds it splits the `PUBLISH` by destination, encodes a `PEER_*` frame, sends it over a peer link, and the owner decodes it, stores it, writes/fsyncs its own log and sends a confirm part back; the entry node waits for every destination part and joins the confirms in original order. A batch whose messages span all three owners therefore pays the forwarding hop and waits for the slowest owner, while a single node has one log, one event loop and no peer links.
- **The backlog publish has almost no consumer work to overlap.** During `mixed-backlog`, `sub-b` is offline, so only `sub-a`'s two consumers run while the 10,000 messages are published (the `sub-b` half of the burst is just stored on its owners' disks). The single node can put almost the whole loop into storing locally. The cluster still pays routing, peer encode/decode, confirm joining, and per-owner fsyncs: broker CPU per 100k messages is 1.00 s versus 0.40 s (`2.5x`), and confirm p99 is 4.29 ms versus 1.25 ms. In `mixed-burst` all four consumers are online and three event loops process publishes and deliveries in parallel, which hides much of that overhead and is why the burst is faster on three nodes.
- **The drain crosses the cluster both ways for every delivery.** A client subscribes on its entry node, but the entry node creates a peer consumer on every node (`docs/cluster.md` §3.3). For messages stored on the other two owners, the owner reads the record, wraps it in `PEER_DELIVER`, the entry node copies/decodes it, remaps the delivery tag and lease, and delivers it to the client; the client's `ACK` then goes back to the entry node and over the peer link to the owner. Credit is split across the three peer consumers, and a starved node asks via `PEER_BLOCKED`/credit rebalancing. That is roughly 4x the drain CPU per message here (1.60 vs 0.40 CPU-s/100k) and is why the drain CPU was 0.08 s versus 0.02 s.
- **The backlog drain is short and reads records already written.** It drains only 5,000 messages (about 30 ms at these rates), so fixed group/consumer startup and tail effects are a larger share than in the 10,000-message burst, where consumption overlaps production and messages are still hot in memory. The backlog's records are read after the publish phase and settle pause; the 128 KiB per-partition tail cache does not hold a whole 5,000-message topic, so the owner has to read older segments from disk. Those reads come from three different drives, including the spinning HDD node (`c`), while the single node reads everything from the NVMe btrfs drive.
- **Different drives amplify the gap in this run.** The earlier all-on-one-disk cluster run (`results/cluster/tables.md`) was only about 7% slower than its single node on backlog drain (227,942 vs 244,545 msg/s) and nearly level on backlog publish (208,369 vs 212,873). Here the three nodes are deliberately placed on NVMe btrfs, SATA SSD xfs and SATA HDD ext4, so a cluster publish batch can be held back by the XFS/HDD owner's `100 ms` interval flush and a drain can wait for the slowest owner's disk reads. That explains why the separate-drive cluster is 27% slower on these phases rather than the ~7% seen on one disk.

This is a trade of the shared-nothing cluster design, not a correctness issue: the cluster still confirms before acknowledging every message on its owner and delivers every message exactly where it was stored; the backlog phases are where the forwarding hop, credit fan-in and heterogeneous disk I/O are most exposed. For workloads that mostly consume while they publish, the burst result shows the extra event loops can still win.

## Tier 1 hot-path rerun (Arteria 1 and 3 nodes)

After the Tier 1 server/router/log optimizations in `docs/tier1-plan.md` (coalesced session
flushes, fire-and-forget batched peer ACKs, raw `PEER_DELIVER` pass-through, zero-clone
`PUBLISH` forwarding with a single-destination fast path, lean ACK credit bookkeeping, page-sized
single-record reads), the same 1-node and 3-node Arteria benchmark was rerun on 2026-12-30 with
the same 6 CPUs / 2 GiB per-node limits and three drive roots:

```sh
bench/run.sh --suite mixed --scale 0.25 --idle 2 --settle 1000 --runs 3 \
  --brokers arteria,arteria-interval,arteria-cluster \
  --cluster-drives /home/aldo/.cache/arteria-bench/data,/media/Backup/podman-volume,/media/Storage/arteria-bench \
  --results results/tier1-arteria-1-3
```

Medians of 3 runs; full tables in `results/tier1-arteria-1-3/tables.md`, baseline in
`results/cluster-3-drives/tables.md`:

| Metric | arteria-interval before | after | arteria-cluster before | after |
| --- | ---: | ---: | ---: | ---: |
| Burst publish (msg/s) | 173,926 | 382,953 | 190,588 | 446,886 |
| Backlog publish (msg/s) | 286,473 | 503,250 | 209,024 | 492,788 |
| Backlog drain (msg/s) | 215,339 | 548,840 | 158,083 | 519,783 |
| Burst confirm p50 (ms) | 1.39 | 0.56 | 1.24 | 0.43 |
| Burst broker CPU-s / 100k msgs | 0.60 | 0.20 | 1.40 | 0.60 |
| Drain broker CPU (s) | 0.02 | 0.01 | 0.08 | 0.03 |

The cluster no longer falls behind on backlog phases: backlog publish is within ~2% of one
interval node and drain within ~5%, while burst throughput is 2.3x the old cluster result.
`arteria` (`sync = "group"`) drain also went from 222,925 to 531,279 msg/s and burst from 78,991
to 90,029 msg/s, with steady CPU unchanged (0.32 s at 500 msg/s).

A later rerun on Blood `0.0.28` (same command, results in
`results/tier1-arteria-1-3-blood-0.0.28/tables.md`) had medians: `arteria-interval` burst
274,137 msg/s (range 267,559-360,066), backlog publish 517,278, drain 537,706; `arteria-cluster`
burst 374,332 (263,931-416,673), backlog publish 399,507 (256,943-494,178), drain 591,636;
steady CPU 0.21 s / 0.32 s and idle RSS 6.9 / 21.1 MiB. Per-message CPU and memory are
essentially unchanged; the 0.0.28 burst/backlog medians have wider run-to-run ranges.

### Six-partition Arteria topics

The benchmark now declares Arteria topics with 6 partitions, matching Kafka
(`ArteriaPartitions` in `bench/Bench/Brokers.fs`), so the mixed workload spreads over every
cluster node instead of putting each topic on one node (`arteria-cluster` publishes can now
touch all three nodes). Same command and drives as above, results in
`results/tier1-arteria-1-3-partitions6/tables.md`:

| Metric | arteria-interval 1p | 6p | arteria-cluster 1p | 6p |
| --- | ---: | ---: | ---: | ---: |
| Burst publish (msg/s) | 274,137 | 315,995 | 374,332 | 440,420 |
| Backlog publish (msg/s) | 517,278 | 400,448 | 399,507 | 542,360 |
| Backlog drain (msg/s) | 537,706 | 541,619 | 591,636 | 525,755 |
| Steady 500/s CPU (s) | 0.21 | 0.28 | 0.32 | 0.41 |
| Steady confirm p99 (ms) | 0.14 | 0.14 | 0.19 | 125.89 |
| Burst confirm p50 / p99 (ms) | 0.56 / 7.40 | 0.70 / 1.37 | 0.46 / 4.21 | 0.44 / 1.65 |

- The cluster now scales on publish: burst is 1.39x and backlog publish 1.35x the single
  interval node, with backlog publish up 36% from the 1-partition run. Drain is within 3% of
  one node.
- The extra partition logs cost single-node CPU at steady load (0.21 s to 0.28 s for
  `arteria-interval`), and `arteria` (`sync = "group"`) paid much more for multiple partition
  fsyncs: burst fell from 88,093 to 48,731 msg/s (backlog publish 98,505 to 48,217), CPU-s per
  100k burst messages rose from 0.50 to 1.20. Its drain rose from 544,204 to 589,978 msg/s.
- The cluster steady p99 rose from 0.19 ms to 125.89 ms because topics now write to the HDD
  node as well; the HDD node's 100 ms background `fdatasync` stalls its event loop's `pwrite`.
  This is the separate HDD fdatasync recommendation, now more visible.

## Limits

- One run, one machine, loopback network. The mix, sizes and rates are assumptions. The cluster run puts three nodes on three different physical drives (NVMe, SATA SSD, SATA HDD), so its aggregate disk latency is not representative of three identical NVMe devices.
- The bench measures the brokers, not application code. Consumers ack immediately; a consumer that works before acking keeps more messages in flight.
- `arteria` against `rabbitmq-classic` and `kafka` is an unlike-for-like comparison of publish rate and latency, because of the durability difference above. `arteria-interval`, `arteria-cluster`, `kafka` and `kafka-cluster` all confirm after writing without an fsync per message and use replication factor 1; compare those rows for throughput and latency.
- Kafka was tested with a single broker and a three-broker KRaft cluster, both with topic replication factor 1 (internal offsets/transaction state use replication factor 3 in the cluster); no broker down, TLS/SASL, exactly-once or cross-datacenter traffic. Consumer-group rebalances and the first-group warmup are part of its lifecycle; the bench keeps `mixed-warmup` out of the conclusions.
- Arteria is at an early phase (`docs/plan.md`). RabbitMQ has features this benchmark does not exercise: clustering, quorum queues, TLS, plugins.
