Each cell is the median of 3 runs, with the range in parentheses.

### Footprint

| Metric | arteria | arteria-interval |
| --- | ---: | ---: |
| Binary or image size (MB) | 3.1 (3.1 to 3.1) | 3.1 (3.1 to 3.1) |
| Start to first accepted connection, empty data (ms) | 13 (11 to 24) | 16 (15 to 17) |
| RabbitMQ's own reported start time (ms) | n/a | n/a |
| Start on the data left by the runs (ms) | 26 (26 to 26) | 17 (16 to 24) |
| Stop after the runs, SIGTERM to exit (ms) | 42 (11 to 49) | 11 (9 to 38) |
| Data on disk after the runs, apparent (MiB) | 16.2 (16.2 to 16.2) | 16.2 (16.2 to 16.2) |
| Data on disk after the runs, allocated (MiB) | 16.2 (16.2 to 16.2) | 16.2 (16.2 to 16.2) |

Arteria binary started directly (no systemd-run), empty data dir, 5 times: median 3.8 ms, min 2.4, max 5.9; RSS at that moment 4.8 MiB.

### idle-start: idle 2 s

| Metric | arteria | arteria-interval |
| --- | ---: | ---: |
| Broker CPU, average cores | 0.0000 (0.0000 to 0.0000) | 0.0000 (0.0000 to 0.0000) |
| RSS (MiB) | 4.8 (4.7 to 4.8) | 4.8 (4.8 to 4.8) |
| Threads | 1 (1 to 1) | 1 (1 to 1) |
| Broker write_bytes (KiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |

### mixed-warmup: publish+consume

800 mixed messages, bodies averaging 397 B, 2 publisher(s) x 256 unconfirmed, 4 consumers

| Metric | arteria | arteria-interval |
| --- | ---: | ---: |
| Published msg/s | 47,188 (34,483 to 53,100) | 103,519 (84,837 to 107,303) |
| Confirm latency p50 (ms) | 3.53 (3.43 to 4.30) | 1.54 (1.46 to 1.98) |
| Confirm latency p99 (ms) | 6.07 (5.68 to 7.01) | 4.18 (3.40 to 4.21) |
| Confirm latency p99.9 (ms) | 6.49 (6.08 to 7.01) | 4.18 (3.40 to 4.21) |
| Consumed msg/s | 47,196 (34,417 to 53,034) | 103,482 (84,821 to 107,199) |
| Wall time (s) | 0.02 (0.01 to 0.03) | 0.01 (0.01 to 0.01) |
| Broker CPU (s) | 0.01 (0.00 to 0.01) | 0.00 (0.00 to 0.00) |
| Broker CPU, average cores | 0.40 (0.00 to 0.67) | 0.00 (0.00 to 0.00) |
| Broker CPU-s per 100k msgs | 1.25 (0.00 to 1.25) | 0.00 (0.00 to 0.00) |
| RSS before (MiB) | 5.1 (5.0 to 5.1) | 5.0 (5.0 to 5.1) |
| RSS peak (MiB) | 6.1 (6.0 to 6.4) | 6.1 (5.9 to 6.2) |
| RSS at end (MiB) | 6.1 (6.0 to 6.4) | 6.1 (5.9 to 6.2) |
| RSS after the settle pause (MiB) | 6.1 (6.0 to 6.4) | 6.1 (5.9 to 6.2) |
| Broker read_bytes (MiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |
| Broker write_bytes per msg | 1,495 (1,475 to 1,700) | 860 (860 to 881) |
| cgroup block writes per msg | 1,495 (1,475 to 1,710) | 164 (159 to 184) |
| Device flushes (whole disk) | 9 (9 to 11) | 2 (2 to 2) |
| Bench client CPU (s) | 0.03 (0.02 to 0.06) | 0.02 (0.02 to 0.04) |

### mixed-steady: publish+consume

3500 mixed messages, bodies averaging 413 B, 2 publisher(s) x 256 unconfirmed, 4 consumers

| Metric | arteria | arteria-interval |
| --- | ---: | ---: |
| Published msg/s | 500 (500 to 500) | 500 (500 to 500) |
| Confirm latency p50 (ms) | 1.05 (1.05 to 1.05) | 0.05 (0.04 to 0.05) |
| Confirm latency p99 (ms) | 2.08 (2.07 to 2.09) | 1.09 (1.08 to 1.11) |
| Confirm latency p99.9 (ms) | 4.92 (4.90 to 13.63) | 1.61 (1.21 to 2.25) |
| Consumed msg/s | 500 (500 to 500) | 500 (500 to 500) |
| Wall time (s) | 7.00 (7.00 to 7.00) | 7.00 (7.00 to 7.00) |
| Broker CPU (s) | 0.32 (0.32 to 0.33) | 0.19 (0.16 to 0.19) |
| Broker CPU, average cores | 0.05 (0.05 to 0.05) | 0.03 (0.02 to 0.03) |
| Broker CPU-s per 100k msgs | 9.14 (9.14 to 9.43) | 5.43 (4.57 to 5.43) |
| RSS before (MiB) | 6.1 (6.0 to 6.4) | 6.1 (5.9 to 6.3) |
| RSS peak (MiB) | 6.8 (6.8 to 7.1) | 7.0 (6.8 to 7.2) |
| RSS at end (MiB) | 6.8 (6.8 to 7.1) | 7.0 (6.8 to 7.2) |
| RSS after the settle pause (MiB) | 6.8 (6.8 to 7.1) | 7.0 (6.8 to 7.2) |
| Broker read_bytes (MiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |
| Broker write_bytes per msg | 77,258 (72,191 to 80,870) | 3,663 (3,593 to 4,407) |
| cgroup block writes per msg | 81,388 (76,318 to 84,987) | 3,766 (3,714 to 4,551) |
| Device flushes (whole disk) | 3,534 (3,532 to 3,541) | 117 (114 to 137) |
| Bench client CPU (s) | 0.87 (0.82 to 1.03) | 0.98 (0.97 to 1.01) |

### mixed-burst: publish+consume

10000 mixed messages, bodies averaging 398 B, 2 publisher(s) x 256 unconfirmed, 4 consumers

| Metric | arteria | arteria-interval |
| --- | ---: | ---: |
| Published msg/s | 58,736 (57,232 to 66,335) | 179,852 (179,590 to 181,918) |
| Confirm latency p50 (ms) | 4.33 (3.55 to 4.39) | 1.29 (1.25 to 1.30) |
| Confirm latency p99 (ms) | 6.39 (5.74 to 9.67) | 2.86 (2.57 to 4.17) |
| Confirm latency p99.9 (ms) | 6.48 (5.80 to 9.73) | 2.93 (2.67 to 4.27) |
| Consumed msg/s | 58,735 (57,232 to 66,329) | 179,813 (179,594 to 181,887) |
| Wall time (s) | 0.17 (0.15 to 0.17) | 0.06 (0.06 to 0.06) |
| Broker CPU (s) | 0.06 (0.06 to 0.06) | 0.05 (0.05 to 0.05) |
| Broker CPU, average cores | 0.35 (0.34 to 0.40) | 0.89 (0.89 to 0.91) |
| Broker CPU-s per 100k msgs | 0.60 (0.60 to 0.60) | 0.50 (0.50 to 0.50) |
| RSS before (MiB) | 6.8 (6.8 to 7.1) | 7.0 (6.8 to 7.2) |
| RSS peak (MiB) | 10.2 (10.0 to 10.4) | 10.2 (10.2 to 10.7) |
| RSS at end (MiB) | 10.2 (10.0 to 10.4) | 10.2 (10.2 to 10.7) |
| RSS after the settle pause (MiB) | 10.2 (10.0 to 10.4) | 10.2 (10.2 to 10.7) |
| Broker read_bytes (MiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |
| Broker write_bytes per msg | 1,646 (1,464 to 1,822) | 711 (701 to 713) |
| cgroup block writes per msg | 1,652 (1,476 to 1,839) | 52 (5 to 53) |
| Device flushes (whole disk) | 108 (90 to 108) | 2 (1 to 2) |
| Bench client CPU (s) | 0.29 (0.28 to 0.33) | 0.26 (0.26 to 0.30) |

### mixed-backlog: publish+consume

10000 mixed messages, bodies averaging 398 B, 2 publisher(s) x 256 unconfirmed, 2 consumers

| Metric | arteria | arteria-interval |
| --- | ---: | ---: |
| Published msg/s | 70,230 (67,946 to 71,583) | 242,572 (211,369 to 248,966) |
| Confirm latency p50 (ms) | 3.42 (3.21 to 3.64) | 0.96 (0.96 to 0.99) |
| Confirm latency p99 (ms) | 5.10 (4.57 to 5.61) | 2.58 (2.45 to 6.70) |
| Confirm latency p99.9 (ms) | 5.14 (4.65 to 6.46) | 2.63 (2.50 to 6.78) |
| Consumed msg/s | 70,229 (67,946 to 71,587) | 242,535 (211,309 to 248,989) |
| Wall time (s) | 0.14 (0.14 to 0.15) | 0.04 (0.04 to 0.05) |
| Broker CPU (s) | 0.06 (0.05 to 0.06) | 0.03 (0.03 to 0.05) |
| Broker CPU, average cores | 0.41 (0.36 to 0.42) | 0.75 (0.71 to 1.04) |
| Broker CPU-s per 100k msgs | 0.60 (0.50 to 0.60) | 0.30 (0.30 to 0.50) |
| RSS before (MiB) | 10.2 (10.0 to 10.4) | 10.2 (10.2 to 10.7) |
| RSS peak (MiB) | 12.7 (12.1 to 12.7) | 12.9 (12.7 to 13.0) |
| RSS at end (MiB) | 12.7 (12.1 to 12.7) | 12.9 (12.7 to 13.0) |
| RSS after the settle pause (MiB) | 12.7 (12.1 to 12.7) | 12.9 (12.7 to 13.0) |
| Broker read_bytes (MiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |
| Broker write_bytes per msg | 1,670 (1,558 to 1,719) | 683 (680 to 686) |
| cgroup block writes per msg | 1,689 (1,578 to 1,746) | 14 (6 to 14) |
| Device flushes (whole disk) | 94 (83 to 97) | 1 (1 to 1) |
| Bench client CPU (s) | 0.23 (0.17 to 0.23) | 0.18 (0.16 to 0.20) |

### mixed-backlog: drain

5000 mixed messages, bodies averaging 398 B, 4 consumers draining the backlog

| Metric | arteria | arteria-interval |
| --- | ---: | ---: |
| Consumed msg/s | 364,751 (341,955 to 402,942) | 350,677 (267,374 to 399,461) |
| Wall time (s) | 0.01 (0.01 to 0.01) | 0.01 (0.01 to 0.02) |
| Broker CPU (s) | 0.01 (0.01 to 0.02) | 0.02 (0.01 to 0.03) |
| Broker CPU, average cores | 0.71 (0.67 to 1.43) | 1.33 (0.77 to 1.58) |
| Broker CPU-s per 100k msgs | 0.20 (0.20 to 0.40) | 0.40 (0.20 to 0.60) |
| RSS before (MiB) | 12.7 (12.1 to 12.7) | 12.9 (12.7 to 13.0) |
| RSS peak (MiB) | 14.2 (13.9 to 14.3) | 14.8 (14.5 to 14.8) |
| RSS at end (MiB) | 14.2 (13.9 to 14.3) | 14.8 (14.5 to 14.8) |
| RSS after the settle pause (MiB) | 14.2 (13.9 to 14.3) | 14.8 (14.5 to 14.8) |
| Broker read_bytes (MiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |
| Broker write_bytes per msg | 38 (37 to 52) | 39 (37 to 39) |
| cgroup block writes per msg | 0 (0 to 17) | 0 (0 to 0) |
| Device flushes (whole disk) | 0 (0 to 1) | 0 (0 to 0) |
| Bench client CPU (s) | 0.10 (0.09 to 0.10) | 0.10 (0.10 to 0.12) |

### idle-after: idle 2 s

| Metric | arteria | arteria-interval |
| --- | ---: | ---: |
| Broker CPU, average cores | 0.0000 (0.0000 to 0.0000) | 0.0000 (0.0000 to 0.0050) |
| RSS (MiB) | 14.2 (13.9 to 14.3) | 14.8 (14.5 to 14.8) |
| Threads | 5 (4 to 5) | 8 (8 to 8) |
| Broker write_bytes (KiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |

### idle-restarted: idle 2 s

| Metric | arteria | arteria-interval |
| --- | ---: | ---: |
| Broker CPU, average cores | 0.0000 (0.0000 to 0.0050) | 0.0000 (0.0000 to 0.0000) |
| RSS (MiB) | 19.8 (19.8 to 19.8) | 19.7 (19.7 to 19.8) |
| Threads | 1 (1 to 1) | 1 (1 to 1) |
| Broker write_bytes (KiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |

