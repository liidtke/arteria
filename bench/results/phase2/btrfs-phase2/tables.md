Each cell is the median of 3 runs, with the range in parentheses.

### Footprint

| Metric | arteria | arteria-interval |
| --- | ---: | ---: |
| Binary or image size (MB) | 3.2 (3.2 to 3.2) | 3.2 (3.2 to 3.2) |
| Start to first accepted connection, empty data (ms) | 18 (15 to 22) | 18 (17 to 19) |
| RabbitMQ's own reported start time (ms) | n/a | n/a |
| Start on the data left by the runs (ms) | 30 (22 to 32) | 32 (24 to 36) |
| Stop after the runs, SIGTERM to exit (ms) | 44 (8 to 50) | 12 (9 to 47) |
| Data on disk after the runs, apparent (MiB) | 16.2 (16.2 to 16.2) | 16.2 (16.2 to 16.2) |
| Data on disk after the runs, allocated (MiB) | 16.2 (16.2 to 16.2) | 16.2 (16.2 to 16.2) |

Arteria binary started directly (no systemd-run), empty data dir, 5 times: median 4.8 ms, min 2.6, max 8.6; RSS at that moment 5.2 MiB.

### idle-start: idle 2 s

| Metric | arteria | arteria-interval |
| --- | ---: | ---: |
| Broker CPU, average cores | 0.0000 (0.0000 to 0.0000) | 0.0000 (0.0000 to 0.0000) |
| RSS (MiB) | 5.1 (5.0 to 5.2) | 5.3 (5.2 to 5.3) |
| Threads | 3 (3 to 3) | 3 (3 to 3) |
| Broker write_bytes (KiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |

### mixed-warmup: publish+consume

800 mixed messages, bodies averaging 397 B, 2 publisher(s) x 256 unconfirmed, 4 consumers

| Metric | arteria | arteria-interval |
| --- | ---: | ---: |
| Published msg/s | 53,632 (36,152 to 59,834) | 133,870 (94,071 to 151,999) |
| Confirm latency p50 (ms) | 3.54 (2.81 to 3.91) | 1.36 (1.28 to 1.45) |
| Confirm latency p99 (ms) | 5.11 (4.09 to 5.53) | 2.58 (2.02 to 5.30) |
| Confirm latency p99.9 (ms) | 5.11 (4.09 to 7.37) | 2.59 (2.02 to 5.30) |
| Consumed msg/s | 53,625 (36,121 to 59,918) | 133,636 (94,036 to 150,376) |
| Wall time (s) | 0.01 (0.01 to 0.03) | 0.01 (0.01 to 0.01) |
| Broker CPU (s) | 0.01 (0.00 to 0.01) | 0.01 (0.01 to 0.01) |
| Broker CPU, average cores | 0.40 (0.00 to 0.77) | 1.67 (1.11 to 2.00) |
| Broker CPU-s per 100k msgs | 1.25 (0.00 to 1.25) | 1.25 (1.25 to 1.25) |
| RSS before (MiB) | 5.3 (5.2 to 5.4) | 5.5 (5.4 to 5.5) |
| RSS peak (MiB) | 6.5 (6.4 to 6.6) | 6.2 (6.2 to 6.3) |
| RSS at end (MiB) | 6.5 (6.4 to 6.6) | 6.2 (6.2 to 6.3) |
| RSS after the settle pause (MiB) | 6.5 (6.4 to 6.6) | 6.3 (6.2 to 6.3) |
| Broker read_bytes (MiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |
| Broker write_bytes per msg | 1,684 (1,679 to 1,725) | 886 (860 to 927) |
| cgroup block writes per msg | 1,700 (1,684 to 1,736) | 205 (164 to 230) |
| Device flushes (whole disk) | 10 (10 to 11) | 2 (2 to 2) |
| Bench client CPU (s) | 0.02 (0.02 to 0.05) | 0.02 (0.02 to 0.03) |

### mixed-steady: publish+consume

3500 mixed messages, bodies averaging 413 B, 2 publisher(s) x 256 unconfirmed, 4 consumers

| Metric | arteria | arteria-interval |
| --- | ---: | ---: |
| Published msg/s | 500 (500 to 500) | 500 (500 to 500) |
| Confirm latency p50 (ms) | 1.05 (1.05 to 1.06) | 0.04 (0.04 to 0.04) |
| Confirm latency p99 (ms) | 2.15 (2.13 to 2.22) | 0.44 (0.22 to 0.56) |
| Confirm latency p99.9 (ms) | 4.91 (4.88 to 8.91) | 1.26 (1.20 to 1.66) |
| Consumed msg/s | 500 (500 to 500) | 500 (500 to 500) |
| Wall time (s) | 7.00 (7.00 to 7.00) | 7.00 (7.00 to 7.00) |
| Broker CPU (s) | 0.33 (0.33 to 0.36) | 0.18 (0.18 to 0.19) |
| Broker CPU, average cores | 0.05 (0.05 to 0.05) | 0.03 (0.03 to 0.03) |
| Broker CPU-s per 100k msgs | 9.43 (9.43 to 10.29) | 5.14 (5.14 to 5.43) |
| RSS before (MiB) | 6.4 (6.3 to 6.5) | 6.3 (6.2 to 6.3) |
| RSS peak (MiB) | 7.1 (7.1 to 7.2) | 7.2 (7.2 to 7.2) |
| RSS at end (MiB) | 7.1 (7.1 to 7.2) | 7.2 (7.2 to 7.2) |
| RSS after the settle pause (MiB) | 7.1 (7.1 to 7.2) | 7.2 (7.2 to 7.2) |
| Broker read_bytes (MiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |
| Broker write_bytes per msg | 72,473 (69,911 to 78,582) | 3,714 (3,263 to 4,231) |
| cgroup block writes per msg | 76,622 (74,012 to 82,802) | 3,819 (3,381 to 4,342) |
| Device flushes (whole disk) | 3,549 (3,529 to 3,563) | 113 (111 to 121) |
| Bench client CPU (s) | 0.91 (0.86 to 1.15) | 1.01 (1.01 to 1.03) |

### mixed-burst: publish+consume

10000 mixed messages, bodies averaging 398 B, 2 publisher(s) x 256 unconfirmed, 4 consumers

| Metric | arteria | arteria-interval |
| --- | ---: | ---: |
| Published msg/s | 72,306 (64,658 to 75,267) | 182,851 (174,078 to 191,434) |
| Confirm latency p50 (ms) | 3.53 (2.97 to 3.71) | 1.28 (1.24 to 1.34) |
| Confirm latency p99 (ms) | 6.02 (4.37 to 9.12) | 2.19 (1.99 to 2.46) |
| Confirm latency p99.9 (ms) | 9.17 (4.49 to 10.19) | 2.47 (2.05 to 2.51) |
| Consumed msg/s | 72,310 (64,662 to 75,255) | 182,873 (174,033 to 191,411) |
| Wall time (s) | 0.14 (0.13 to 0.15) | 0.06 (0.05 to 0.06) |
| Broker CPU (s) | 0.07 (0.07 to 0.07) | 0.05 (0.05 to 0.05) |
| Broker CPU, average cores | 0.51 (0.45 to 0.53) | 0.91 (0.86 to 0.96) |
| Broker CPU-s per 100k msgs | 0.70 (0.70 to 0.70) | 0.50 (0.50 to 0.50) |
| RSS before (MiB) | 7.1 (7.1 to 7.2) | 7.2 (7.2 to 7.2) |
| RSS peak (MiB) | 10.5 (10.3 to 10.6) | 10.2 (10.2 to 10.3) |
| RSS at end (MiB) | 10.5 (10.3 to 10.6) | 10.2 (10.2 to 10.3) |
| RSS after the settle pause (MiB) | 10.5 (10.3 to 10.6) | 10.2 (10.2 to 10.3) |
| Broker read_bytes (MiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |
| Broker write_bytes per msg | 1,649 (1,528 to 1,834) | 705 (704 to 715) |
| cgroup block writes per msg | 1,667 (1,536 to 1,850) | 47 (9 to 55) |
| Device flushes (whole disk) | 103 (97 to 111) | 2 (1 to 2) |
| Bench client CPU (s) | 0.27 (0.27 to 0.30) | 0.26 (0.24 to 0.28) |

### mixed-backlog: publish+consume

10000 mixed messages, bodies averaging 398 B, 2 publisher(s) x 256 unconfirmed, 2 consumers

| Metric | arteria | arteria-interval |
| --- | ---: | ---: |
| Published msg/s | 84,583 (82,904 to 88,289) | 244,643 (217,139 to 268,920) |
| Confirm latency p50 (ms) | 3.11 (2.58 to 3.15) | 0.97 (0.86 to 0.99) |
| Confirm latency p99 (ms) | 4.42 (4.23 to 4.87) | 1.91 (1.71 to 5.83) |
| Confirm latency p99.9 (ms) | 4.43 (4.28 to 4.92) | 2.01 (1.97 to 6.46) |
| Consumed msg/s | 84,593 (82,908 to 88,295) | 244,541 (217,160 to 268,956) |
| Wall time (s) | 0.12 (0.11 to 0.12) | 0.04 (0.04 to 0.05) |
| Broker CPU (s) | 0.06 (0.05 to 0.06) | 0.04 (0.03 to 0.05) |
| Broker CPU, average cores | 0.50 (0.42 to 0.53) | 0.95 (0.79 to 1.06) |
| Broker CPU-s per 100k msgs | 0.60 (0.50 to 0.60) | 0.40 (0.30 to 0.50) |
| RSS before (MiB) | 10.3 (10.2 to 10.4) | 10.2 (10.2 to 10.3) |
| RSS peak (MiB) | 12.6 (12.2 to 13.1) | 12.5 (12.2 to 12.6) |
| RSS at end (MiB) | 12.6 (12.2 to 13.1) | 12.5 (12.2 to 12.6) |
| RSS after the settle pause (MiB) | 12.6 (12.2 to 13.1) | 12.5 (12.2 to 12.6) |
| Broker read_bytes (MiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |
| Broker write_bytes per msg | 1,630 (1,628 to 1,840) | 686 (685 to 692) |
| cgroup block writes per msg | 1,668 (1,666 to 1,862) | 11 (10 to 16) |
| Device flushes (whole disk) | 100 (98 to 101) | 2 (1 to 2) |
| Bench client CPU (s) | 0.19 (0.18 to 0.24) | 0.20 (0.17 to 0.20) |

### mixed-backlog: drain

5000 mixed messages, bodies averaging 398 B, 4 consumers draining the backlog

| Metric | arteria | arteria-interval |
| --- | ---: | ---: |
| Consumed msg/s | 360,888 (336,312 to 417,037) | 356,512 (353,593 to 400,099) |
| Wall time (s) | 0.01 (0.01 to 0.02) | 0.01 (0.01 to 0.01) |
| Broker CPU (s) | 0.02 (0.01 to 0.02) | 0.02 (0.01 to 0.02) |
| Broker CPU, average cores | 1.25 (0.83 to 1.43) | 1.33 (0.77 to 1.43) |
| Broker CPU-s per 100k msgs | 0.40 (0.20 to 0.40) | 0.40 (0.20 to 0.40) |
| RSS before (MiB) | 12.6 (12.2 to 13.1) | 12.5 (12.2 to 12.6) |
| RSS peak (MiB) | 14.2 (14.1 to 14.4) | 13.8 (13.8 to 14.2) |
| RSS at end (MiB) | 14.2 (14.1 to 14.4) | 13.8 (13.8 to 14.2) |
| RSS after the settle pause (MiB) | 14.2 (14.1 to 14.4) | 13.8 (13.8 to 14.2) |
| Broker read_bytes (MiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |
| Broker write_bytes per msg | 39 (37 to 52) | 39 (38 to 52) |
| cgroup block writes per msg | 0 (0 to 15) | 0 (0 to 16) |
| Device flushes (whole disk) | 0 (0 to 1) | 0 (0 to 1) |
| Bench client CPU (s) | 0.11 (0.10 to 0.11) | 0.11 (0.10 to 0.11) |

### idle-after: idle 2 s

| Metric | arteria | arteria-interval |
| --- | ---: | ---: |
| Broker CPU, average cores | 0.0000 (0.0000 to 0.0000) | 0.0000 (0.0000 to 0.0000) |
| RSS (MiB) | 13.3 (12.8 to 14.4) | 13.0 (12.9 to 13.0) |
| Threads | 5 (5 to 5) | 9 (9 to 9) |
| Broker write_bytes (KiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |

### idle-restarted: idle 2 s

| Metric | arteria | arteria-interval |
| --- | ---: | ---: |
| Broker CPU, average cores | 0.0000 (0.0000 to 0.0050) | 0.0000 (0.0000 to 0.0000) |
| RSS (MiB) | 13.9 (13.8 to 13.9) | 13.9 (13.7 to 14.0) |
| Threads | 3 (3 to 3) | 3 (3 to 3) |
| Broker write_bytes (KiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |

