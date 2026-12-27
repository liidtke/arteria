# Arteria vs RabbitMQ benchmark

This benchmark compares the CPU and memory that Arteria and RabbitMQ use under the same messages and the same topic and queue layout. It also reports throughput, confirm latency and disk writes, because they explain the CPU and memory numbers.

## What is compared

| Name | What it is |
| --- | --- |
| `arteria` | The broker binary with `sync = "group"`: a publish is confirmed after fsync. |
| `arteria-interval` | The same binary with its default `sync = "interval"`: a publish is confirmed once written, and written topics are fsynced every 100 ms. |
| `rabbitmq-classic` | `rabbitmq:management` in a podman container: durable fanout exchanges, durable classic queues, persistent messages, publisher confirms. |
| `arteria-cluster` | Three nodes of the same binary on this machine (`docs/cluster.md`), each with `sync = "interval"`, in one systemd scope, so CPU and memory are the sum of the three. Publisher `i` connects to node `i % 3` and consumer `i` to node `(i + 1) % 3`, so publishes go to their partition's owner over a peer link, and every consumer gathers deliveries from all three nodes. Not in the default `--brokers`; compare it with `arteria-interval` for the cost of the forwarding hop. |

Arteria runs in its own systemd scope, so it has a cgroup like the RabbitMQ container does. Both brokers get the same client code (`Arteria.Client` and `RabbitMQ.Client`), the same token and the same data disk (`~/.cache/arteria-bench/data`, never tmpfs).

`arteria` and RabbitMQ classic queues do not have the same durability. `arteria` fsyncs before it confirms, so it pays about one device flush per message at low rates, and a confirm survives a power loss. RabbitMQ classic queues confirm once the message is written, without a flush ([RabbitMQ: how are the messages stored](https://www.rabbitmq.com/blog/2025/01/17/how-are-the-messages-stored)); they made 0 to 2 flushes per scenario here. `arteria-interval` makes the same trade as RabbitMQ: a machine crash can lose what was confirmed in the last 100 ms, a broker crash loses nothing. Compare publish rate and latency between `arteria-interval` and `rabbitmq-classic`.

## The mixed workload

One layout and one set of messages, the same for both brokers. On Arteria a topic and a subscription; on RabbitMQ a fanout exchange per topic and a queue per subscription.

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

A sampler reads each broker every 200 ms.

- **CPU:** `utime + stime` of every process in the broker's cgroup, so RabbitMQ's `beam.smp`, `epmd` and helpers all count. The tables show CPU seconds, average cores, and CPU seconds per 100,000 messages. The cgroup's `cpu.stat` is recorded as a cross-check.
- **Memory:** RSS summed over the broker's processes at the start of a phase, at its peak, at its end and after the settle pause. The cgroup's anonymous memory peak is in `results.json`.
- **Disk:** bytes written by the broker per message, and device flush requests for the whole disk during the phase.
- **Client CPU:** the bench client's own CPU, to show when the client rather than the broker was the limit.

Latency is the time from publish to the broker's confirm. Bodies are JSON without a timestamp, so end-to-end latency is not measured.

## How to run

Prerequisites: the broker binary at `~/.cache/arteria-bench/arteria` (`blood build arteria.main -o ~/.cache/arteria-bench/arteria`), podman for RabbitMQ, and the .NET SDK.

```sh
bench/run.sh --suite mixed --scale 0.25 --idle 2 --settle 1000   # about 1 minute
bench/run.sh --suite mixed                                       # full length, about 5 minutes
bench/run.sh --suite mixed --runs 3                              # three passes, tables show medians and ranges
bench/run.sh --brokers arteria                                   # one broker only (arteria, arteria-interval, arteria-cluster or rabbitmq-classic)
bench/run.sh --brokers arteria-interval,arteria-cluster --results results/cluster   # one node against three
```

`--scale` shrinks the message counts and the steady duration, `--idle` is the length of the idle phases in seconds (default 10) and `--settle` is the pause after each phase in milliseconds (default 5000).

`run.sh` removes its own container, volume, systemd scopes and data directory when it ends. It does not touch `some-rabbit` or `some-arteria`: the bench uses its own ports (Arteria 25680, RabbitMQ 25672) and container name.

Results go to `bench/results/`, or to `--results DIR` (relative to `bench/`):

| File | Content |
| --- | --- |
| `tables.md` | The tables, one section per scenario and phase |
| `results.json`, `phases.csv` | Every number of every phase |
| `samples-<broker>-<run>.csv` | The 200 ms samples, for plotting |

Run it on an otherwise idle machine. Two runs at once, or other heavy work, change the CPU and memory numbers.

## Results

Three quick runs (`--suite mixed --scale 0.25 --idle 2 --settle 1000 --runs 3`, 4.5 minutes in total) on 2026-12-25: AMD Ryzen 9 9900X (24 threads), 60 GiB RAM, NVMe with btrfs, RabbitMQ 4.3.5 (`rabbitmq:management` image of 2026-08-18), Arteria built from the checkout after `21795a0` with parallel fsyncs and `sync = "interval"`. Cells are medians of the three runs. The full tables, with ranges, are in `results/tables.md`.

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

## Cluster

Three quick runs of one node against a three-node cluster on the same machine (`--suite mixed --scale 0.25 --idle 2 --settle 1000 --runs 3 --brokers arteria-interval,arteria-cluster --results results/cluster`, under 3 minutes) on 2026-12-26, same machine as above, Arteria built from the checkout after `9219683`. Both use `sync = "interval"`. Cells are medians; full tables in `results/cluster/tables.md`.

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

## Limits

- One run, one machine, loopback network, one disk. The mix, sizes and rates are assumptions.
- The bench measures the brokers, not application code. Consumers ack immediately; a consumer that works before acking keeps more messages in flight.
- `arteria` against `rabbitmq-classic` is an unlike-for-like comparison of publish rate and latency, because of the durability difference above. `arteria-interval` is the like-for-like one.
- Arteria is at an early phase (`docs/plan.md`). RabbitMQ has features this benchmark does not exercise: clustering, quorum queues, TLS, plugins.
