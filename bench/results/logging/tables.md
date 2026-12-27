### Footprint

| Metric | arteria | arteria-interval | rabbitmq-classic |
| --- | ---: | ---: | ---: |
| Binary or image size (MB) | 3.3 | 3.3 | 256.6 |
| Start to first accepted connection, empty data (ms) | 11 | 16 | 1,160 |
| RabbitMQ's own reported start time (ms) | n/a | n/a | 1,097 |
| Start on the data left by the runs (ms) | 16 | 32 | 1,238 |
| Stop after the runs, SIGTERM to exit (ms) | 3 | 11 | 1,216 |
| Data on disk after the runs, apparent (MiB) | 16.2 | 16.2 | 0.2 |
| Data on disk after the runs, allocated (MiB) | 16.2 | 16.2 | 0.2 |

Arteria binary started directly (no systemd-run), empty data dir, 5 times: median 4.7 ms, min 2.4, max 5.2; RSS at that moment 4.9 MiB.

### idle-start: idle 2 s

| Metric | arteria | arteria-interval | rabbitmq-classic |
| --- | ---: | ---: | ---: |
| Broker CPU, average cores | 0.0000 | 0.0000 | 0.0000 |
| RSS (MiB) | 4.9 | 4.9 | 202.4 |
| Threads | 1 | 1 | 69 |
| Broker write_bytes (KiB) | 0.0 | 0.0 | 32.0 |

### mixed-warmup: publish+consume

800 mixed messages, bodies averaging 397 B, 2 publisher(s) x 256 unconfirmed, 4 consumers

| Metric | arteria | arteria-interval | rabbitmq-classic |
| --- | ---: | ---: | ---: |
| Published msg/s | 33,073 | 97,565 | 35,265 |
| Confirm latency p50 (ms) | 4.58 | 1.62 | 2.91 |
| Confirm latency p99 (ms) | 5.41 | 4.34 | 4.84 |
| Confirm latency p99.9 (ms) | 7.14 | 4.34 | 5.74 |
| Consumed msg/s | 32,992 | 97,676 | 35,442 |
| Wall time (s) | 0.03 | 0.01 | 0.02 |
| Broker CPU (s) | 0.01 | 0.00 | 0.06 |
| Broker CPU, average cores | 0.37 | 0.00 | 2.61 |
| Broker CPU-s per 100k msgs | 1.25 | 0.00 | 7.50 |
| RSS before (MiB) | 5.2 | 5.1 | 197.0 |
| RSS peak (MiB) | 6.5 | 6.1 | 200.8 |
| RSS at end (MiB) | 6.5 | 6.1 | 200.8 |
| RSS after the settle pause (MiB) | 6.6 | 6.1 | 199.1 |
| Broker read_bytes (MiB) | 0.0 | 0.0 | 0.0 |
| Broker write_bytes per msg | 1,495 | 881 | 870 |
| cgroup block writes per msg | 1,495 | 184 | 56 |
| Device flushes (whole disk) | 9 | 2 | 1 |
| Bench client CPU (s) | 0.07 | 0.02 | 0.06 |

### mixed-steady: publish+consume

3500 mixed messages, bodies averaging 413 B, 2 publisher(s) x 256 unconfirmed, 4 consumers

| Metric | arteria | arteria-interval | rabbitmq-classic |
| --- | ---: | ---: | ---: |
| Published msg/s | 500 | 500 | 500 |
| Confirm latency p50 (ms) | 1.05 | 0.04 | 0.17 |
| Confirm latency p99 (ms) | 1.82 | 0.96 | 0.33 |
| Confirm latency p99.9 (ms) | 4.97 | 1.33 | 0.50 |
| Consumed msg/s | 500 | 500 | 500 |
| Wall time (s) | 7.00 | 7.00 | 7.00 |
| Broker CPU (s) | 0.34 | 0.20 | 0.92 |
| Broker CPU, average cores | 0.05 | 0.03 | 0.13 |
| Broker CPU-s per 100k msgs | 9.71 | 5.71 | 26.29 |
| RSS before (MiB) | 6.6 | 6.1 | 197.1 |
| RSS peak (MiB) | 7.2 | 6.9 | 197.1 |
| RSS at end (MiB) | 7.2 | 6.9 | 173.7 |
| RSS after the settle pause (MiB) | 7.2 | 6.9 | 170.5 |
| Broker read_bytes (MiB) | 0.0 | 0.0 | 0.0 |
| Broker write_bytes per msg | 75,314 | 3,683 | 15,605 |
| cgroup block writes per msg | 79,431 | 3,822 | 13 |
| Device flushes (whole disk) | 3,542 | 126 | 3 |
| Bench client CPU (s) | 1.15 | 1.03 | 1.48 |

### mixed-burst: publish+consume

10000 mixed messages, bodies averaging 398 B, 2 publisher(s) x 256 unconfirmed, 4 consumers

| Metric | arteria | arteria-interval | rabbitmq-classic |
| --- | ---: | ---: | ---: |
| Published msg/s | 57,310 | 141,689 | 98,314 |
| Confirm latency p50 (ms) | 4.55 | 1.72 | 2.40 |
| Confirm latency p99 (ms) | 5.99 | 3.11 | 4.39 |
| Confirm latency p99.9 (ms) | 6.23 | 3.31 | 4.76 |
| Consumed msg/s | 57,307 | 141,661 | 98,520 |
| Wall time (s) | 0.17 | 0.07 | 0.10 |
| Broker CPU (s) | 0.08 | 0.06 | 0.55 |
| Broker CPU, average cores | 0.46 | 0.85 | 5.39 |
| Broker CPU-s per 100k msgs | 0.80 | 0.60 | 5.50 |
| RSS before (MiB) | 7.2 | 6.9 | 169.8 |
| RSS peak (MiB) | 10.5 | 10.0 | 186.4 |
| RSS at end (MiB) | 10.5 | 10.0 | 186.4 |
| RSS after the settle pause (MiB) | 10.5 | 10.0 | 184.9 |
| Broker read_bytes (MiB) | 0.0 | 0.0 | 0.0 |
| Broker write_bytes per msg | 1,756 | 707 | 734 |
| cgroup block writes per msg | 1,768 | 12 | 0 |
| Device flushes (whole disk) | 98 | 1 | 0 |
| Bench client CPU (s) | 0.35 | 0.29 | 0.54 |

### mixed-backlog: publish+consume

10000 mixed messages, bodies averaging 398 B, 2 publisher(s) x 256 unconfirmed, 2 consumers

| Metric | arteria | arteria-interval | rabbitmq-classic |
| --- | ---: | ---: | ---: |
| Published msg/s | 62,510 | 190,816 | 106,146 |
| Confirm latency p50 (ms) | 4.22 | 1.14 | 2.31 |
| Confirm latency p99 (ms) | 4.84 | 6.22 | 3.89 |
| Confirm latency p99.9 (ms) | 4.99 | 6.33 | 4.66 |
| Consumed msg/s | 62,875 | 190,833 | 106,541 |
| Wall time (s) | 0.16 | 0.05 | 0.10 |
| Broker CPU (s) | 0.07 | 0.05 | 0.40 |
| Broker CPU, average cores | 0.44 | 0.94 | 4.21 |
| Broker CPU-s per 100k msgs | 0.70 | 0.50 | 4.00 |
| RSS before (MiB) | 10.5 | 10.0 | 178.6 |
| RSS peak (MiB) | 13.2 | 12.3 | 208.1 |
| RSS at end (MiB) | 13.2 | 12.3 | 208.1 |
| RSS after the settle pause (MiB) | 13.2 | 12.3 | 205.6 |
| Broker read_bytes (MiB) | 0.0 | 0.0 | 0.0 |
| Broker write_bytes per msg | 1,781 | 686 | 997 |
| cgroup block writes per msg | 1,815 | 17 | 0 |
| Device flushes (whole disk) | 100 | 1 | 0 |
| Bench client CPU (s) | 0.22 | 0.22 | 0.36 |

### mixed-backlog: drain

5000 mixed messages, bodies averaging 398 B, 4 consumers draining the backlog

| Metric | arteria | arteria-interval | rabbitmq-classic |
| --- | ---: | ---: | ---: |
| Consumed msg/s | 227,165 | 246,820 | 124,314 |
| Wall time (s) | 0.02 | 0.02 | 0.04 |
| Broker CPU (s) | 0.03 | 0.02 | 0.13 |
| Broker CPU, average cores | 1.25 | 1.00 | 3.17 |
| Broker CPU-s per 100k msgs | 0.60 | 0.40 | 2.60 |
| RSS before (MiB) | 13.2 | 12.3 | 202.3 |
| RSS peak (MiB) | 14.5 | 13.9 | 237.0 |
| RSS at end (MiB) | 14.5 | 13.9 | 237.0 |
| RSS after the settle pause (MiB) | 14.5 | 13.9 | 234.1 |
| Broker read_bytes (MiB) | 0.0 | 0.0 | 0.0 |
| Broker write_bytes per msg | 39 | 38 | 0 |
| cgroup block writes per msg | 0 | 0 | 0 |
| Device flushes (whole disk) | 0 | 0 | 0 |
| Bench client CPU (s) | 0.13 | 0.11 | 0.16 |

### idle-after: idle 2 s

| Metric | arteria | arteria-interval | rabbitmq-classic |
| --- | ---: | ---: | ---: |
| Broker CPU, average cores | 0.0000 | 0.0000 | 0.0050 |
| RSS (MiB) | 14.5 | 13.9 | 227.5 |
| Threads | 4 | 8 | 69 |
| Broker write_bytes (KiB) | 0.0 | 0.0 | 0.0 |

### idle-restarted: idle 2 s

| Metric | arteria | arteria-interval | rabbitmq-classic |
| --- | ---: | ---: | ---: |
| Broker CPU, average cores | 0.0000 | 0.0050 | 0.0000 |
| RSS (MiB) | 19.8 | 19.7 | 198.7 |
| Threads | 1 | 1 | 69 |
| Broker write_bytes (KiB) | 0.0 | 0.0 | 0.0 |

