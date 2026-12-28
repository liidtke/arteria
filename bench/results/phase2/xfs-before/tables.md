Each cell is the median of 3 runs, with the range in parentheses.

### Footprint

| Metric | arteria | arteria-interval |
| --- | ---: | ---: |
| Binary or image size (MB) | 3.1 (3.1 to 3.1) | 3.1 (3.1 to 3.1) |
| Start to first accepted connection, empty data (ms) | 22 (19 to 25) | 18 (16 to 60) |
| RabbitMQ's own reported start time (ms) | n/a | n/a |
| Start on the data left by the runs (ms) | 18 (17 to 36) | 17 (15 to 25) |
| Stop after the runs, SIGTERM to exit (ms) | 8 (6 to 10) | 14 (11 to 52) |
| Data on disk after the runs, apparent (MiB) | 16.2 (16.2 to 16.2) | 16.2 (16.2 to 16.2) |
| Data on disk after the runs, allocated (MiB) | 21.6 (21.6 to 21.6) | 21.6 (21.5 to 21.8) |

Arteria binary started directly (no systemd-run), empty data dir, 5 times: median 6.9 ms, min 5.6, max 17.6; RSS at that moment 4.8 MiB.

### idle-start: idle 2 s

| Metric | arteria | arteria-interval |
| --- | ---: | ---: |
| Broker CPU, average cores | 0.0000 (0.0000 to 0.0000) | 0.0000 (0.0000 to 0.0000) |
| RSS (MiB) | 4.7 (4.7 to 4.8) | 4.8 (4.8 to 4.8) |
| Threads | 1 (1 to 1) | 1 (1 to 1) |
| Broker write_bytes (KiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |

### mixed-warmup: publish+consume

800 mixed messages, bodies averaging 397 B, 2 publisher(s) x 256 unconfirmed, 4 consumers

| Metric | arteria | arteria-interval |
| --- | ---: | ---: |
| Published msg/s | 5,509 (3,118 to 39,127) | 95,907 (94,621 to 113,242) |
| Confirm latency p50 (ms) | 10.97 (5.52 to 11.51) | 1.20 (1.15 to 1.47) |
| Confirm latency p99 (ms) | 122.35 (7.95 to 228.54) | 5.54 (3.78 to 5.68) |
| Confirm latency p99.9 (ms) | 122.42 (7.95 to 229.27) | 5.55 (3.78 to 5.69) |
| Consumed msg/s | 5,509 (3,116 to 39,133) | 95,823 (94,448 to 112,153) |
| Wall time (s) | 0.15 (0.02 to 0.26) | 0.01 (0.01 to 0.01) |
| Broker CPU (s) | 0.01 (0.01 to 0.01) | 0.00 (0.00 to 0.00) |
| Broker CPU, average cores | 0.07 (0.04 to 0.48) | 0.00 (0.00 to 0.00) |
| Broker CPU-s per 100k msgs | 1.25 (1.25 to 1.25) | 0.00 (0.00 to 0.00) |
| RSS before (MiB) | 5.0 (4.9 to 5.0) | 5.1 (5.0 to 5.1) |
| RSS peak (MiB) | 6.0 (5.9 to 6.2) | 6.2 (6.0 to 6.5) |
| RSS at end (MiB) | 6.0 (5.9 to 6.2) | 6.2 (6.0 to 6.5) |
| RSS after the settle pause (MiB) | 6.0 (5.9 to 6.2) | 6.2 (6.0 to 6.5) |
| Broker read_bytes (MiB) | 0.1 (0.0 to 0.1) | 0.0 (0.0 to 0.0) |
| Broker write_bytes per msg | 778 (778 to 788) | 717 (717 to 717) |
| cgroup block writes per msg | 892 (889 to 929) | 49 (47 to 118) |
| Device flushes (whole disk) | 32 (32 to 34) | 4 (4 to 4) |
| Bench client CPU (s) | 0.03 (0.02 to 0.12) | 0.02 (0.02 to 0.03) |

### mixed-steady: publish+consume

3500 mixed messages, bodies averaging 413 B, 2 publisher(s) x 256 unconfirmed, 4 consumers

| Metric | arteria | arteria-interval |
| --- | ---: | ---: |
| Published msg/s | 500 (500 to 500) | 500 (500 to 500) |
| Confirm latency p50 (ms) | 0.82 (0.80 to 0.85) | 0.05 (0.05 to 0.05) |
| Confirm latency p99 (ms) | 2.50 (2.29 to 162.36) | 15.96 (1.15 to 150.10) |
| Confirm latency p99.9 (ms) | 10.92 (4.39 to 226.50) | 27.43 (1.95 to 213.76) |
| Consumed msg/s | 500 (500 to 500) | 500 (500 to 500) |
| Wall time (s) | 7.00 (7.00 to 7.00) | 7.00 (7.00 to 7.00) |
| Broker CPU (s) | 0.14 (0.14 to 0.15) | 0.16 (0.15 to 0.16) |
| Broker CPU, average cores | 0.02 (0.02 to 0.02) | 0.02 (0.02 to 0.02) |
| Broker CPU-s per 100k msgs | 4.00 (4.00 to 4.29) | 4.57 (4.29 to 4.57) |
| RSS before (MiB) | 6.0 (5.9 to 6.2) | 6.2 (6.0 to 6.5) |
| RSS peak (MiB) | 6.9 (6.8 to 7.1) | 7.1 (7.0 to 7.2) |
| RSS at end (MiB) | 6.9 (6.8 to 7.1) | 7.1 (7.0 to 7.2) |
| RSS after the settle pause (MiB) | 6.9 (6.8 to 7.1) | 7.1 (7.0 to 7.2) |
| Broker read_bytes (MiB) | 0.1 (0.1 to 0.2) | 0.1 (0.1 to 0.3) |
| Broker write_bytes per msg | 4,879 (4,688 to 4,882) | 1,230 (1,218 to 1,233) |
| cgroup block writes per msg | 7,158 (6,912 to 7,259) | 1,743 (1,711 to 1,744) |
| Device flushes (whole disk) | 7,121 (6,780 to 7,131) | 546 (544 to 548) |
| Bench client CPU (s) | 0.89 (0.87 to 1.16) | 1.04 (0.99 to 1.05) |

### mixed-burst: publish+consume

10000 mixed messages, bodies averaging 398 B, 2 publisher(s) x 256 unconfirmed, 4 consumers

| Metric | arteria | arteria-interval |
| --- | ---: | ---: |
| Published msg/s | 51,375 (25,015 to 52,053) | 195,710 (177,931 to 205,235) |
| Confirm latency p50 (ms) | 4.61 (4.45 to 4.72) | 1.09 (1.05 to 1.12) |
| Confirm latency p99 (ms) | 12.14 (7.07 to 219.64) | 4.49 (3.79 to 7.30) |
| Confirm latency p99.9 (ms) | 12.32 (7.15 to 219.72) | 7.57 (3.87 to 9.35) |
| Consumed msg/s | 51,387 (25,012 to 52,051) | 195,462 (177,803 to 205,272) |
| Wall time (s) | 0.20 (0.19 to 0.40) | 0.05 (0.05 to 0.06) |
| Broker CPU (s) | 0.06 (0.06 to 0.06) | 0.05 (0.04 to 0.05) |
| Broker CPU, average cores | 0.31 (0.15 to 0.31) | 0.98 (0.71 to 1.02) |
| Broker CPU-s per 100k msgs | 0.60 (0.60 to 0.60) | 0.50 (0.40 to 0.50) |
| RSS before (MiB) | 6.9 (6.8 to 7.1) | 7.1 (7.1 to 7.2) |
| RSS peak (MiB) | 9.8 (9.8 to 10.1) | 10.2 (10.1 to 10.5) |
| RSS at end (MiB) | 9.8 (9.8 to 10.1) | 10.2 (10.1 to 10.5) |
| RSS after the settle pause (MiB) | 9.8 (9.8 to 10.1) | 10.2 (10.1 to 10.5) |
| Broker read_bytes (MiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |
| Broker write_bytes per msg | 761 (761 to 761) | 698 (698 to 698) |
| cgroup block writes per msg | 799 (784 to 817) | 4 (3 to 23) |
| Device flushes (whole disk) | 317 (313 to 319) | 4 (3 to 4) |
| Bench client CPU (s) | 0.30 (0.28 to 0.37) | 0.28 (0.27 to 0.31) |

### mixed-backlog: publish+consume

10000 mixed messages, bodies averaging 398 B, 2 publisher(s) x 256 unconfirmed, 2 consumers

| Metric | arteria | arteria-interval |
| --- | ---: | ---: |
| Published msg/s | 56,747 (55,394 to 59,153) | 257,437 (241,115 to 266,719) |
| Confirm latency p50 (ms) | 4.29 (4.21 to 4.47) | 0.82 (0.81 to 0.83) |
| Confirm latency p99 (ms) | 7.18 (6.54 to 7.30) | 3.63 (3.42 to 7.38) |
| Confirm latency p99.9 (ms) | 7.26 (6.61 to 7.37) | 3.72 (3.50 to 7.49) |
| Consumed msg/s | 56,744 (55,394 to 59,158) | 257,595 (241,122 to 266,731) |
| Wall time (s) | 0.18 (0.17 to 0.18) | 0.04 (0.04 to 0.04) |
| Broker CPU (s) | 0.04 (0.04 to 0.05) | 0.04 (0.04 to 0.04) |
| Broker CPU, average cores | 0.24 (0.22 to 0.28) | 1.03 (0.98 to 1.05) |
| Broker CPU-s per 100k msgs | 0.40 (0.40 to 0.50) | 0.40 (0.40 to 0.40) |
| RSS before (MiB) | 9.8 (9.8 to 10.1) | 10.2 (10.1 to 10.5) |
| RSS peak (MiB) | 12.1 (11.8 to 12.4) | 12.6 (12.1 to 12.7) |
| RSS at end (MiB) | 12.1 (11.8 to 12.4) | 12.6 (12.1 to 12.7) |
| RSS after the settle pause (MiB) | 12.1 (11.8 to 12.4) | 12.6 (12.1 to 12.7) |
| Broker read_bytes (MiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |
| Broker write_bytes per msg | 742 (742 to 742) | 678 (678 to 678) |
| cgroup block writes per msg | 785 (780 to 797) | 3 (2 to 3) |
| Device flushes (whole disk) | 313 (305 to 316) | 3 (3 to 3) |
| Bench client CPU (s) | 0.18 (0.18 to 0.20) | 0.19 (0.18 to 0.21) |

### mixed-backlog: drain

5000 mixed messages, bodies averaging 398 B, 4 consumers draining the backlog

| Metric | arteria | arteria-interval |
| --- | ---: | ---: |
| Consumed msg/s | 327,315 (321,704 to 347,457) | 341,454 (285,343 to 355,396) |
| Wall time (s) | 0.02 (0.02 to 0.02) | 0.01 (0.01 to 0.02) |
| Broker CPU (s) | 0.01 (0.01 to 0.01) | 0.01 (0.01 to 0.02) |
| Broker CPU, average cores | 0.62 (0.62 to 0.62) | 0.67 (0.59 to 1.33) |
| Broker CPU-s per 100k msgs | 0.20 (0.20 to 0.20) | 0.20 (0.20 to 0.40) |
| RSS before (MiB) | 12.1 (11.8 to 12.4) | 12.6 (12.1 to 12.7) |
| RSS peak (MiB) | 13.9 (13.7 to 13.9) | 14.3 (14.0 to 14.4) |
| RSS at end (MiB) | 13.9 (13.7 to 13.9) | 14.3 (14.0 to 14.4) |
| RSS after the settle pause (MiB) | 13.9 (13.7 to 13.9) | 14.3 (14.0 to 14.4) |
| Broker read_bytes (MiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |
| Broker write_bytes per msg | 39 (39 to 39) | 39 (38 to 39) |
| cgroup block writes per msg | 0 (0 to 6) | 0 (0 to 0) |
| Device flushes (whole disk) | 0 (0 to 2) | 0 (0 to 0) |
| Bench client CPU (s) | 0.11 (0.10 to 0.12) | 0.12 (0.11 to 0.13) |

### idle-after: idle 2 s

| Metric | arteria | arteria-interval |
| --- | ---: | ---: |
| Broker CPU, average cores | 0.0000 (0.0000 to 0.0050) | 0.0000 (0.0000 to 0.0050) |
| RSS (MiB) | 13.9 (13.7 to 13.9) | 14.3 (14.0 to 14.4) |
| Threads | 7 (5 to 8) | 8 (8 to 8) |
| Broker write_bytes (KiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |

### idle-restarted: idle 2 s

| Metric | arteria | arteria-interval |
| --- | ---: | ---: |
| Broker CPU, average cores | 0.0000 (0.0000 to 0.0000) | 0.0000 (0.0000 to 0.0000) |
| RSS (MiB) | 19.7 (19.6 to 19.8) | 19.8 (19.7 to 19.8) |
| Threads | 1 (1 to 1) | 1 (1 to 1) |
| Broker write_bytes (KiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |

