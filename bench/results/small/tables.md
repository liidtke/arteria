### Footprint

| Metric | arteria | arteria-interval | arteria-cluster | rabbitmq-classic |
| --- | ---: | ---: | ---: | ---: |
| Binary or image size (MB) | 3.0 | 3.0 | 3.0 | 256.6 |
| Start to first accepted connection, empty data (ms) | 13 | 20 | 25 | 1,330 |
| RabbitMQ's own reported start time (ms) | n/a | n/a | n/a | 1,218 |
| Start on the data left by the runs (ms) | 22 | 30 | 28 | 1,668 |
| Stop after the runs, SIGTERM to exit (ms) | 46 | 47 | 49 | 1,231 |
| Data on disk after the runs, apparent (MiB) | 16.2 | 16.2 | 16.2 | 0.2 |
| Data on disk after the runs, allocated (MiB) | 16.2 | 16.2 | 16.3 | 0.2 |

Arteria binary started directly (no systemd-run), empty data dir, 5 times: median 4.8 ms, min 2.7, max 8.8; RSS at that moment 4.6 MiB.

### idle-start: idle 2 s

| Metric | arteria | arteria-interval | arteria-cluster | rabbitmq-classic |
| --- | ---: | ---: | ---: | ---: |
| Broker CPU, average cores | 0.0000 | 0.0000 | 0.0000 | 0.0000 |
| RSS (MiB) | 4.7 | 4.7 | 18.1 | 217.5 |
| Threads | 1 | 1 | 4 | 69 |
| Broker write_bytes (KiB) | 0.0 | 0.0 | 0.0 | 48.0 |

### mixed-warmup: publish+consume

800 mixed messages, bodies averaging 397 B, 2 publisher(s) x 256 unconfirmed, 4 consumers

| Metric | arteria | arteria-interval | arteria-cluster | rabbitmq-classic |
| --- | ---: | ---: | ---: | ---: |
| Published msg/s | 31,933 | 108,275 | 117,395 | 36,076 |
| Confirm latency p50 (ms) | 4.46 | 1.58 | 1.64 | 2.33 |
| Confirm latency p99 (ms) | 6.99 | 3.43 | 3.56 | 3.79 |
| Confirm latency p99.9 (ms) | 7.03 | 3.44 | 3.56 | 5.60 |
| Consumed msg/s | 31,963 | 107,409 | 117,196 | 36,295 |
| Wall time (s) | 0.03 | 0.01 | 0.01 | 0.02 |
| Broker CPU (s) | 0.00 | 0.01 | 0.00 | 0.05 |
| Broker CPU, average cores | 0.00 | 1.25 | 0.00 | 2.27 |
| Broker CPU-s per 100k msgs | 0.00 | 1.25 | 0.00 | 6.25 |
| RSS before (MiB) | 4.9 | 4.9 | 18.6 | 209.9 |
| RSS peak (MiB) | 6.3 | 6.0 | 20.6 | 214.1 |
| RSS at end (MiB) | 6.3 | 6.0 | 20.6 | 214.1 |
| RSS after the settle pause (MiB) | 6.3 | 6.0 | 20.6 | 211.7 |
| Broker read_bytes (MiB) | 0.0 | 0.0 | 0.0 | 0.0 |
| Broker write_bytes per msg | 1,556 | 819 | 799 | 865 |
| cgroup block writes per msg | 1,562 | 123 | 169 | 0 |
| Device flushes (whole disk) | 10 | 1 | 1 | 0 |
| Bench client CPU (s) | 0.05 | 0.02 | 0.03 | 0.07 |

### mixed-steady: publish+consume

3500 mixed messages, bodies averaging 413 B, 2 publisher(s) x 256 unconfirmed, 4 consumers

| Metric | arteria | arteria-interval | arteria-cluster | rabbitmq-classic |
| --- | ---: | ---: | ---: | ---: |
| Published msg/s | 500 | 500 | 500 | 500 |
| Confirm latency p50 (ms) | 1.05 | 0.04 | 0.06 | 0.19 |
| Confirm latency p99 (ms) | 2.11 | 1.09 | 1.19 | 0.36 |
| Confirm latency p99.9 (ms) | 5.08 | 2.18 | 2.46 | 0.63 |
| Consumed msg/s | 500 | 500 | 500 | 500 |
| Wall time (s) | 7.00 | 7.00 | 7.00 | 7.00 |
| Broker CPU (s) | 0.35 | 0.17 | 0.37 | 1.04 |
| Broker CPU, average cores | 0.05 | 0.02 | 0.05 | 0.15 |
| Broker CPU-s per 100k msgs | 10.00 | 4.86 | 10.57 | 29.71 |
| RSS before (MiB) | 6.3 | 6.1 | 20.6 | 205.2 |
| RSS peak (MiB) | 6.9 | 6.9 | 21.7 | 206.1 |
| RSS at end (MiB) | 6.9 | 6.9 | 21.7 | 182.3 |
| RSS after the settle pause (MiB) | 6.9 | 6.9 | 21.7 | 181.7 |
| Broker read_bytes (MiB) | 0.0 | 0.0 | 0.0 | 0.0 |
| Broker write_bytes per msg | 77,597 | 2,947 | 6,369 | 15,624 |
| cgroup block writes per msg | 81,714 | 3,049 | 6,693 | 13 |
| Device flushes (whole disk) | 3,537 | 114 | 305 | 2 |
| Bench client CPU (s) | 1.20 | 1.01 | 1.06 | 1.51 |

### mixed-burst: publish+consume

10000 mixed messages, bodies averaging 398 B, 2 publisher(s) x 256 unconfirmed, 4 consumers

| Metric | arteria | arteria-interval | arteria-cluster | rabbitmq-classic |
| --- | ---: | ---: | ---: | ---: |
| Published msg/s | 55,002 | 149,725 | 183,269 | 100,085 |
| Confirm latency p50 (ms) | 4.66 | 1.60 | 1.29 | 2.42 |
| Confirm latency p99 (ms) | 6.83 | 2.90 | 2.78 | 4.68 |
| Confirm latency p99.9 (ms) | 6.84 | 2.95 | 3.45 | 5.59 |
| Consumed msg/s | 55,002 | 149,718 | 183,349 | 100,477 |
| Wall time (s) | 0.18 | 0.07 | 0.06 | 0.10 |
| Broker CPU (s) | 0.08 | 0.07 | 0.13 | 0.54 |
| Broker CPU, average cores | 0.44 | 1.04 | 2.36 | 5.35 |
| Broker CPU-s per 100k msgs | 0.80 | 0.70 | 1.30 | 5.40 |
| RSS before (MiB) | 6.9 | 6.9 | 21.7 | 181.6 |
| RSS peak (MiB) | 10.2 | 10.0 | 26.0 | 200.9 |
| RSS at end (MiB) | 10.2 | 10.0 | 26.0 | 200.9 |
| RSS after the settle pause (MiB) | 10.2 | 10.0 | 26.0 | 197.6 |
| Broker read_bytes (MiB) | 0.0 | 0.0 | 0.0 | 0.0 |
| Broker write_bytes per msg | 1,762 | 706 | 705 | 750 |
| cgroup block writes per msg | 1,802 | 10 | 9 | 0 |
| Device flushes (whole disk) | 108 | 1 | 1 | 0 |
| Bench client CPU (s) | 0.30 | 0.28 | 0.35 | 0.54 |

### mixed-backlog: publish+consume

10000 mixed messages, bodies averaging 398 B, 2 publisher(s) x 256 unconfirmed, 2 consumers

| Metric | arteria | arteria-interval | arteria-cluster | rabbitmq-classic |
| --- | ---: | ---: | ---: | ---: |
| Published msg/s | 68,227 | 208,556 | 218,634 | 125,434 |
| Confirm latency p50 (ms) | 3.50 | 1.14 | 1.04 | 1.86 |
| Confirm latency p99 (ms) | 5.74 | 2.42 | 2.51 | 4.74 |
| Confirm latency p99.9 (ms) | 5.79 | 2.62 | 2.99 | 5.42 |
| Consumed msg/s | 68,209 | 208,627 | 218,950 | 125,901 |
| Wall time (s) | 0.15 | 0.05 | 0.05 | 0.08 |
| Broker CPU (s) | 0.06 | 0.04 | 0.09 | 0.32 |
| Broker CPU, average cores | 0.41 | 0.83 | 1.96 | 3.95 |
| Broker CPU-s per 100k msgs | 0.60 | 0.40 | 0.90 | 3.20 |
| RSS before (MiB) | 10.2 | 10.0 | 26.0 | 195.5 |
| RSS peak (MiB) | 12.5 | 12.0 | 28.6 | 214.0 |
| RSS at end (MiB) | 12.5 | 12.0 | 28.6 | 214.0 |
| RSS after the settle pause (MiB) | 12.5 | 12.0 | 28.6 | 210.6 |
| Broker read_bytes (MiB) | 0.0 | 0.0 | 0.0 | 0.0 |
| Broker write_bytes per msg | 1,728 | 688 | 685 | 946 |
| cgroup block writes per msg | 1,744 | 12 | 9 | 0 |
| Device flushes (whole disk) | 85 | 1 | 1 | 0 |
| Bench client CPU (s) | 0.21 | 0.19 | 0.25 | 0.25 |

### mixed-backlog: drain

5000 mixed messages, bodies averaging 398 B, 4 consumers draining the backlog

| Metric | arteria | arteria-interval | arteria-cluster | rabbitmq-classic |
| --- | ---: | ---: | ---: | ---: |
| Consumed msg/s | 227,788 | 239,944 | 215,391 | 119,197 |
| Wall time (s) | 0.02 | 0.02 | 0.02 | 0.04 |
| Broker CPU (s) | 0.01 | 0.01 | 0.05 | 0.15 |
| Broker CPU, average cores | 0.42 | 0.48 | 2.08 | 3.49 |
| Broker CPU-s per 100k msgs | 0.20 | 0.20 | 1.00 | 3.00 |
| RSS before (MiB) | 12.6 | 12.0 | 28.6 | 207.6 |
| RSS peak (MiB) | 13.8 | 14.1 | 31.9 | 241.6 |
| RSS at end (MiB) | 13.8 | 14.1 | 31.9 | 241.6 |
| RSS after the settle pause (MiB) | 13.8 | 14.1 | 31.9 | 238.8 |
| Broker read_bytes (MiB) | 0.0 | 0.0 | 0.0 | 0.0 |
| Broker write_bytes per msg | 39 | 55 | 39 | 0 |
| cgroup block writes per msg | 0 | 18 | 0 | 0 |
| Device flushes (whole disk) | 0 | 1 | 0 | 0 |
| Bench client CPU (s) | 0.11 | 0.10 | 0.11 | 0.16 |

### idle-after: idle 2 s

| Metric | arteria | arteria-interval | arteria-cluster | rabbitmq-classic |
| --- | ---: | ---: | ---: | ---: |
| Broker CPU, average cores | 0.0000 | 0.0000 | 0.0000 | 0.0000 |
| RSS (MiB) | 13.8 | 14.1 | 31.9 | 232.3 |
| Threads | 4 | 8 | 11 | 69 |
| Broker write_bytes (KiB) | 0.0 | 0.0 | 0.0 | 0.0 |

### idle-restarted: idle 2 s

| Metric | arteria | arteria-interval | arteria-cluster | rabbitmq-classic |
| --- | ---: | ---: | ---: | ---: |
| Broker CPU, average cores | 0.0000 | 0.0000 | 0.0000 | 0.0000 |
| RSS (MiB) | 19.5 | 19.6 | 33.2 | 200.3 |
| Threads | 1 | 1 | 4 | 69 |
| Broker write_bytes (KiB) | 0.0 | 0.0 | 0.0 | 0.0 |

