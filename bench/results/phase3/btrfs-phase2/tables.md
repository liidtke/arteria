Each cell is the median of 3 runs, with the range in parentheses.

### Footprint

| Metric | arteria | arteria-interval |
| --- | ---: | ---: |
| Binary or image size (MB) | 3.2 (3.2 to 3.2) | 3.2 (3.2 to 3.2) |
| Start to first accepted connection, empty data (ms) | 20 (12 to 26) | 17 (14 to 20) |
| RabbitMQ's own reported start time (ms) | n/a | n/a |
| Start on the data left by the runs (ms) | 32 (28 to 89) | 41 (36 to 42) |
| Stop after the runs, SIGTERM to exit (ms) | 49 (48 to 50) | 37 (13 to 49) |
| Data on disk after the runs, apparent (MiB) | 16.2 (16.2 to 16.2) | 16.2 (16.2 to 16.2) |
| Data on disk after the runs, allocated (MiB) | 16.2 (16.2 to 16.2) | 16.2 (16.2 to 16.2) |

Arteria binary started directly (no systemd-run), empty data dir, 5 times: median 4.5 ms, min 2.4, max 4.7; RSS at that moment 5.3 MiB.

### idle-start: idle 2 s

| Metric | arteria | arteria-interval |
| --- | ---: | ---: |
| Broker CPU, average cores | 0.0000 (0.0000 to 0.0000) | 0.0000 (0.0000 to 0.0000) |
| RSS (MiB) | 5.2 (5.1 to 5.3) | 5.2 (5.1 to 5.3) |
| Threads | 3 (3 to 3) | 3 (3 to 3) |
| Broker write_bytes (KiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |

### mixed-warmup: publish+consume

800 mixed messages, bodies averaging 397 B, 2 publisher(s) x 256 unconfirmed, 4 consumers

| Metric | arteria | arteria-interval |
| --- | ---: | ---: |
| Published msg/s | 48,200 (10,972 to 57,837) | 147,746 (132,154 to 150,048) |
| Confirm latency p50 (ms) | 3.96 (3.72 to 5.28) | 1.39 (1.35 to 1.41) |
| Confirm latency p99 (ms) | 5.73 (4.25 to 53.60) | 2.08 (1.96 to 2.57) |
| Confirm latency p99.9 (ms) | 5.73 (4.28 to 54.53) | 2.08 (1.96 to 2.61) |
| Consumed msg/s | 48,200 (10,975 to 57,833) | 146,952 (132,002 to 149,146) |
| Wall time (s) | 0.02 (0.01 to 0.07) | 0.01 (0.01 to 0.01) |
| Broker CPU (s) | 0.01 (0.01 to 0.01) | 0.00 (0.00 to 0.01) |
| Broker CPU, average cores | 0.59 (0.13 to 0.71) | 0.00 (0.00 to 1.67) |
| Broker CPU-s per 100k msgs | 1.25 (1.25 to 1.25) | 0.00 (0.00 to 1.25) |
| RSS before (MiB) | 5.4 (5.3 to 5.5) | 5.4 (5.3 to 5.5) |
| RSS peak (MiB) | 6.6 (6.5 to 6.8) | 6.2 (6.1 to 6.4) |
| RSS at end (MiB) | 6.6 (6.5 to 6.8) | 6.2 (6.1 to 6.4) |
| RSS after the settle pause (MiB) | 6.6 (6.5 to 6.8) | 6.2 (6.1 to 6.4) |
| Broker read_bytes (MiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |
| Broker write_bytes per msg | 1,644 (1,556 to 1,869) | 886 (881 to 886) |
| cgroup block writes per msg | 1,654 (1,562 to 1,894) | 189 (179 to 200) |
| Device flushes (whole disk) | 10 (10 to 13) | 2 (2 to 2) |
| Bench client CPU (s) | 0.03 (0.02 to 0.05) | 0.02 (0.02 to 0.03) |

### mixed-steady: publish+consume

3500 mixed messages, bodies averaging 413 B, 2 publisher(s) x 256 unconfirmed, 4 consumers

| Metric | arteria | arteria-interval |
| --- | ---: | ---: |
| Published msg/s | 500 (500 to 500) | 500 (500 to 500) |
| Confirm latency p50 (ms) | 1.06 (1.05 to 1.07) | 0.04 (0.04 to 0.04) |
| Confirm latency p99 (ms) | 2.35 (2.10 to 2.78) | 0.51 (0.26 to 79.46) |
| Confirm latency p99.9 (ms) | 6.80 (4.82 to 16.77) | 1.23 (1.21 to 142.64) |
| Consumed msg/s | 500 (500 to 500) | 500 (500 to 500) |
| Wall time (s) | 7.00 (7.00 to 7.00) | 7.00 (7.00 to 7.00) |
| Broker CPU (s) | 0.37 (0.34 to 0.37) | 0.17 (0.17 to 0.20) |
| Broker CPU, average cores | 0.05 (0.05 to 0.05) | 0.02 (0.02 to 0.03) |
| Broker CPU-s per 100k msgs | 10.57 (9.71 to 10.57) | 4.86 (4.86 to 5.71) |
| RSS before (MiB) | 6.5 (6.3 to 6.5) | 6.2 (6.1 to 6.4) |
| RSS peak (MiB) | 7.3 (7.2 to 7.3) | 7.1 (7.0 to 7.3) |
| RSS at end (MiB) | 7.3 (7.2 to 7.3) | 7.1 (7.0 to 7.3) |
| RSS after the settle pause (MiB) | 7.3 (7.2 to 7.3) | 7.1 (7.0 to 7.3) |
| Broker read_bytes (MiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |
| Broker write_bytes per msg | 77,171 (72,437 to 81,725) | 3,649 (2,850 to 4,260) |
| cgroup block writes per msg | 81,324 (76,532 to 85,840) | 3,764 (2,961 to 4,375) |
| Device flushes (whole disk) | 3,529 (3,511 to 3,547) | 113 (109 to 113) |
| Bench client CPU (s) | 0.92 (0.86 to 1.21) | 1.02 (0.99 to 1.04) |

### mixed-burst: publish+consume

10000 mixed messages, bodies averaging 398 B, 2 publisher(s) x 256 unconfirmed, 4 consumers

| Metric | arteria | arteria-interval |
| --- | ---: | ---: |
| Published msg/s | 76,082 (74,492 to 87,982) | 175,093 (172,015 to 183,151) |
| Confirm latency p50 (ms) | 3.01 (2.63 to 3.24) | 1.28 (1.26 to 1.33) |
| Confirm latency p99 (ms) | 4.33 (3.98 to 6.18) | 3.29 (2.67 to 6.12) |
| Confirm latency p99.9 (ms) | 5.40 (4.08 to 8.85) | 3.95 (2.71 to 6.26) |
| Consumed msg/s | 76,086 (74,495 to 87,980) | 175,077 (172,010 to 183,130) |
| Wall time (s) | 0.13 (0.11 to 0.14) | 0.06 (0.06 to 0.06) |
| Broker CPU (s) | 0.08 (0.07 to 0.08) | 0.05 (0.05 to 0.06) |
| Broker CPU, average cores | 0.61 (0.59 to 0.61) | 0.88 (0.85 to 1.09) |
| Broker CPU-s per 100k msgs | 0.80 (0.70 to 0.80) | 0.50 (0.50 to 0.60) |
| RSS before (MiB) | 7.3 (7.2 to 7.3) | 7.1 (7.0 to 7.3) |
| RSS peak (MiB) | 10.4 (10.3 to 10.4) | 10.3 (10.2 to 10.5) |
| RSS at end (MiB) | 10.4 (10.3 to 10.4) | 10.3 (10.2 to 10.5) |
| RSS after the settle pause (MiB) | 10.4 (10.3 to 10.4) | 10.3 (10.2 to 10.5) |
| Broker read_bytes (MiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |
| Broker write_bytes per msg | 1,635 (1,518 to 1,769) | 706 (705 to 713) |
| cgroup block writes per msg | 1,631 (1,518 to 1,771) | 45 (10 to 52) |
| Device flushes (whole disk) | 93 (85 to 97) | 2 (1 to 2) |
| Bench client CPU (s) | 0.27 (0.27 to 0.31) | 0.30 (0.22 to 0.30) |

### mixed-backlog: publish+consume

10000 mixed messages, bodies averaging 398 B, 2 publisher(s) x 256 unconfirmed, 2 consumers

| Metric | arteria | arteria-interval |
| --- | ---: | ---: |
| Published msg/s | 79,869 (73,110 to 81,244) | 247,143 (237,031 to 261,974) |
| Confirm latency p50 (ms) | 3.17 (3.07 to 3.39) | 0.97 (0.89 to 1.00) |
| Confirm latency p99 (ms) | 4.61 (4.35 to 4.70) | 1.65 (1.41 to 1.93) |
| Confirm latency p99.9 (ms) | 4.64 (4.60 to 4.77) | 1.69 (1.65 to 1.95) |
| Consumed msg/s | 79,878 (73,112 to 81,255) | 247,214 (236,824 to 261,907) |
| Wall time (s) | 0.13 (0.12 to 0.14) | 0.04 (0.04 to 0.04) |
| Broker CPU (s) | 0.07 (0.06 to 0.08) | 0.04 (0.03 to 0.04) |
| Broker CPU, average cores | 0.56 (0.44 to 0.63) | 0.98 (0.71 to 1.03) |
| Broker CPU-s per 100k msgs | 0.70 (0.60 to 0.80) | 0.40 (0.30 to 0.40) |
| RSS before (MiB) | 10.4 (10.3 to 10.4) | 10.2 (10.0 to 10.5) |
| RSS peak (MiB) | 12.9 (12.4 to 13.1) | 12.5 (12.2 to 12.6) |
| RSS at end (MiB) | 12.9 (12.4 to 13.1) | 12.5 (12.2 to 12.6) |
| RSS after the settle pause (MiB) | 12.9 (12.4 to 13.1) | 12.5 (12.2 to 12.6) |
| Broker read_bytes (MiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |
| Broker write_bytes per msg | 1,797 (1,663 to 1,808) | 686 (680 to 688) |
| cgroup block writes per msg | 1,834 (1,694 to 1,835) | 11 (9 to 11) |
| Device flushes (whole disk) | 103 (99 to 113) | 1 (1 to 1) |
| Bench client CPU (s) | 0.23 (0.21 to 0.23) | 0.19 (0.16 to 0.20) |

### mixed-backlog: drain

5000 mixed messages, bodies averaging 398 B, 4 consumers draining the backlog

| Metric | arteria | arteria-interval |
| --- | ---: | ---: |
| Consumed msg/s | 354,837 (351,048 to 364,019) | 379,191 (370,033 to 405,481) |
| Wall time (s) | 0.01 (0.01 to 0.02) | 0.01 (0.01 to 0.01) |
| Broker CPU (s) | 0.01 (0.01 to 0.02) | 0.02 (0.01 to 0.02) |
| Broker CPU, average cores | 0.71 (0.62 to 1.33) | 1.43 (0.77 to 1.54) |
| Broker CPU-s per 100k msgs | 0.20 (0.20 to 0.40) | 0.40 (0.20 to 0.40) |
| RSS before (MiB) | 12.4 (12.3 to 12.9) | 12.5 (12.2 to 12.6) |
| RSS peak (MiB) | 14.1 (14.0 to 14.7) | 14.0 (13.8 to 14.3) |
| RSS at end (MiB) | 14.1 (14.0 to 14.7) | 14.0 (13.8 to 14.3) |
| RSS after the settle pause (MiB) | 14.1 (14.0 to 14.7) | 14.0 (13.8 to 14.3) |
| Broker read_bytes (MiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |
| Broker write_bytes per msg | 34 (34 to 39) | 39 (39 to 39) |
| cgroup block writes per msg | 0 (0 to 0) | 0 (0 to 0) |
| Device flushes (whole disk) | 0 (0 to 0) | 0 (0 to 0) |
| Bench client CPU (s) | 0.10 (0.10 to 0.11) | 0.11 (0.11 to 0.11) |

### idle-after: idle 2 s

| Metric | arteria | arteria-interval |
| --- | ---: | ---: |
| Broker CPU, average cores | 0.0000 (0.0000 to 0.0000) | 0.0000 (0.0000 to 0.0000) |
| RSS (MiB) | 12.9 (12.6 to 13.8) | 12.6 (12.3 to 13.7) |
| Threads | 6 (5 to 8) | 9 (9 to 9) |
| Broker write_bytes (KiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |

### idle-restarted: idle 2 s

| Metric | arteria | arteria-interval |
| --- | ---: | ---: |
| Broker CPU, average cores | 0.0000 (0.0000 to 0.0000) | 0.0000 (0.0000 to 0.0000) |
| RSS (MiB) | 14.0 (13.9 to 14.0) | 13.9 (13.9 to 14.0) |
| Threads | 3 (3 to 3) | 3 (3 to 3) |
| Broker write_bytes (KiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |

