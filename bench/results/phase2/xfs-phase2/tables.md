Each cell is the median of 3 runs, with the range in parentheses.

### Footprint

| Metric | arteria | arteria-interval |
| --- | ---: | ---: |
| Binary or image size (MB) | 3.2 (3.2 to 3.2) | 3.2 (3.2 to 3.2) |
| Start to first accepted connection, empty data (ms) | 26 (18 to 37) | 22 (16 to 58) |
| RabbitMQ's own reported start time (ms) | n/a | n/a |
| Start on the data left by the runs (ms) | 24 (23 to 32) | 31 (26 to 51) |
| Stop after the runs, SIGTERM to exit (ms) | 5 (4 to 50) | 14 (12 to 51) |
| Data on disk after the runs, apparent (MiB) | 16.2 (16.2 to 16.2) | 16.2 (16.2 to 16.2) |
| Data on disk after the runs, allocated (MiB) | 21.6 (21.6 to 21.6) | 21.6 (21.6 to 21.8) |

Arteria binary started directly (no systemd-run), empty data dir, 5 times: median 4.7 ms, min 4.6, max 9.4; RSS at that moment 5.3 MiB.

### idle-start: idle 2 s

| Metric | arteria | arteria-interval |
| --- | ---: | ---: |
| Broker CPU, average cores | 0.0000 (0.0000 to 0.0000) | 0.0000 (0.0000 to 0.0000) |
| RSS (MiB) | 5.2 (5.0 to 5.3) | 5.3 (5.2 to 5.3) |
| Threads | 3 (3 to 3) | 3 (3 to 3) |
| Broker write_bytes (KiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |

### mixed-warmup: publish+consume

800 mixed messages, bodies averaging 397 B, 2 publisher(s) x 256 unconfirmed, 4 consumers

| Metric | arteria | arteria-interval |
| --- | ---: | ---: |
| Published msg/s | 26,591 (13,047 to 47,041) | 137,260 (133,940 to 165,461) |
| Confirm latency p50 (ms) | 7.44 (4.13 to 13.61) | 1.62 (1.11 to 1.64) |
| Confirm latency p99 (ms) | 10.12 (5.53 to 30.83) | 2.06 (2.04 to 2.28) |
| Confirm latency p99.9 (ms) | 10.14 (5.55 to 30.84) | 2.06 (2.04 to 2.28) |
| Consumed msg/s | 26,601 (13,049 to 47,047) | 136,741 (132,684 to 164,654) |
| Wall time (s) | 0.03 (0.02 to 0.06) | 0.01 (0.01 to 0.01) |
| Broker CPU (s) | 0.01 (0.01 to 0.01) | 0.00 (0.00 to 0.01) |
| Broker CPU, average cores | 0.31 (0.16 to 0.56) | 0.00 (0.00 to 1.67) |
| Broker CPU-s per 100k msgs | 1.25 (1.25 to 1.25) | 0.00 (0.00 to 1.25) |
| RSS before (MiB) | 5.4 (5.2 to 5.5) | 5.5 (5.4 to 5.5) |
| RSS peak (MiB) | 6.6 (6.2 to 6.7) | 6.5 (6.3 to 6.6) |
| RSS at end (MiB) | 6.6 (6.2 to 6.7) | 6.5 (6.3 to 6.6) |
| RSS after the settle pause (MiB) | 6.6 (6.2 to 6.7) | 6.5 (6.3 to 6.6) |
| Broker read_bytes (MiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |
| Broker write_bytes per msg | 773 (768 to 783) | 712 (712 to 712) |
| cgroup block writes per msg | 860 (851 to 936) | 56 (35 to 100) |
| Device flushes (whole disk) | 31 (28 to 32) | 4 (1 to 4) |
| Bench client CPU (s) | 0.03 (0.02 to 0.06) | 0.02 (0.02 to 0.03) |

### mixed-steady: publish+consume

3500 mixed messages, bodies averaging 413 B, 2 publisher(s) x 256 unconfirmed, 4 consumers

| Metric | arteria | arteria-interval |
| --- | ---: | ---: |
| Published msg/s | 500 (500 to 500) | 500 (500 to 500) |
| Confirm latency p50 (ms) | 0.81 (0.81 to 0.84) | 0.05 (0.05 to 0.05) |
| Confirm latency p99 (ms) | 2.54 (2.37 to 256.65) | 2.71 (0.96 to 232.58) |
| Confirm latency p99.9 (ms) | 6.95 (4.23 to 321.12) | 9.86 (4.48 to 298.02) |
| Consumed msg/s | 500 (500 to 500) | 500 (500 to 500) |
| Wall time (s) | 7.00 (7.00 to 7.00) | 7.00 (7.00 to 7.00) |
| Broker CPU (s) | 0.18 (0.17 to 0.19) | 0.15 (0.14 to 0.16) |
| Broker CPU, average cores | 0.03 (0.02 to 0.03) | 0.02 (0.02 to 0.02) |
| Broker CPU-s per 100k msgs | 5.14 (4.86 to 5.43) | 4.29 (4.00 to 4.57) |
| RSS before (MiB) | 6.2 (6.1 to 6.6) | 6.2 (6.1 to 6.3) |
| RSS peak (MiB) | 7.1 (7.1 to 7.1) | 7.2 (7.2 to 7.3) |
| RSS at end (MiB) | 7.1 (7.1 to 7.1) | 7.2 (7.2 to 7.3) |
| RSS after the settle pause (MiB) | 7.1 (7.1 to 7.1) | 7.2 (7.2 to 7.3) |
| Broker read_bytes (MiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |
| Broker write_bytes per msg | 4,878 (4,624 to 4,885) | 1,228 (1,201 to 1,230) |
| cgroup block writes per msg | 7,327 (6,694 to 7,417) | 1,675 (1,634 to 1,718) |
| Device flushes (whole disk) | 7,126 (6,658 to 7,134) | 543 (513 to 543) |
| Bench client CPU (s) | 0.82 (0.81 to 1.22) | 1.03 (0.99 to 1.05) |

### mixed-burst: publish+consume

10000 mixed messages, bodies averaging 398 B, 2 publisher(s) x 256 unconfirmed, 4 consumers

| Metric | arteria | arteria-interval |
| --- | ---: | ---: |
| Published msg/s | 65,661 (65,418 to 67,499) | 214,359 (209,936 to 226,594) |
| Confirm latency p50 (ms) | 3.65 (3.62 to 3.74) | 1.10 (1.07 to 1.11) |
| Confirm latency p99 (ms) | 5.59 (4.68 to 5.94) | 2.05 (1.60 to 2.42) |
| Confirm latency p99.9 (ms) | 6.01 (5.30 to 7.21) | 2.49 (1.65 to 2.88) |
| Consumed msg/s | 65,665 (65,302 to 67,500) | 214,357 (210,121 to 226,486) |
| Wall time (s) | 0.15 (0.15 to 0.15) | 0.05 (0.04 to 0.05) |
| Broker CPU (s) | 0.06 (0.05 to 0.07) | 0.05 (0.05 to 0.05) |
| Broker CPU, average cores | 0.40 (0.33 to 0.46) | 1.06 (1.04 to 1.11) |
| Broker CPU-s per 100k msgs | 0.60 (0.50 to 0.70) | 0.50 (0.50 to 0.50) |
| RSS before (MiB) | 7.1 (7.1 to 7.1) | 7.2 (7.2 to 7.3) |
| RSS peak (MiB) | 10.4 (10.3 to 10.5) | 10.4 (10.3 to 10.5) |
| RSS at end (MiB) | 10.4 (10.3 to 10.5) | 10.4 (10.3 to 10.5) |
| RSS after the settle pause (MiB) | 10.4 (10.3 to 10.5) | 10.4 (10.3 to 10.5) |
| Broker read_bytes (MiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |
| Broker write_bytes per msg | 761 (761 to 761) | 698 (698 to 698) |
| cgroup block writes per msg | 794 (779 to 801) | 2 (2 to 4) |
| Device flushes (whole disk) | 300 (300 to 307) | 3 (3 to 4) |
| Bench client CPU (s) | 0.27 (0.27 to 0.30) | 0.25 (0.24 to 0.27) |

### mixed-backlog: publish+consume

10000 mixed messages, bodies averaging 398 B, 2 publisher(s) x 256 unconfirmed, 2 consumers

| Metric | arteria | arteria-interval |
| --- | ---: | ---: |
| Published msg/s | 71,593 (67,637 to 72,299) | 290,047 (247,080 to 307,473) |
| Confirm latency p50 (ms) | 3.32 (3.25 to 3.50) | 0.82 (0.76 to 0.83) |
| Confirm latency p99 (ms) | 4.94 (4.76 to 6.52) | 1.46 (1.30 to 5.95) |
| Confirm latency p99.9 (ms) | 5.00 (4.79 to 6.64) | 1.52 (1.36 to 6.40) |
| Consumed msg/s | 71,969 (67,635 to 72,302) | 290,094 (247,136 to 307,406) |
| Wall time (s) | 0.14 (0.14 to 0.15) | 0.04 (0.03 to 0.04) |
| Broker CPU (s) | 0.05 (0.05 to 0.05) | 0.03 (0.03 to 0.04) |
| Broker CPU, average cores | 0.36 (0.34 to 0.36) | 0.91 (0.73 to 1.14) |
| Broker CPU-s per 100k msgs | 0.50 (0.50 to 0.50) | 0.30 (0.30 to 0.40) |
| RSS before (MiB) | 10.1 (10.1 to 10.5) | 10.4 (10.3 to 10.5) |
| RSS peak (MiB) | 12.4 (12.4 to 13.0) | 13.0 (12.4 to 13.1) |
| RSS at end (MiB) | 12.4 (12.4 to 13.0) | 13.0 (12.4 to 13.1) |
| RSS after the settle pause (MiB) | 12.4 (12.4 to 13.0) | 13.0 (12.4 to 13.1) |
| Broker read_bytes (MiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |
| Broker write_bytes per msg | 741 (741 to 741) | 678 (678 to 678) |
| cgroup block writes per msg | 779 (760 to 788) | 2 (2 to 3) |
| Device flushes (whole disk) | 298 (296 to 315) | 3 (3 to 4) |
| Bench client CPU (s) | 0.20 (0.16 to 0.20) | 0.18 (0.18 to 0.21) |

### mixed-backlog: drain

5000 mixed messages, bodies averaging 398 B, 4 consumers draining the backlog

| Metric | arteria | arteria-interval |
| --- | ---: | ---: |
| Consumed msg/s | 347,802 (276,185 to 388,018) | 374,241 (334,422 to 406,836) |
| Wall time (s) | 0.02 (0.01 to 0.02) | 0.01 (0.01 to 0.02) |
| Broker CPU (s) | 0.01 (0.01 to 0.01) | 0.01 (0.01 to 0.02) |
| Broker CPU, average cores | 0.62 (0.53 to 0.77) | 0.77 (0.71 to 1.25) |
| Broker CPU-s per 100k msgs | 0.20 (0.20 to 0.20) | 0.20 (0.20 to 0.40) |
| RSS before (MiB) | 12.4 (12.4 to 13.0) | 13.0 (12.4 to 13.1) |
| RSS peak (MiB) | 14.1 (14.0 to 14.6) | 14.3 (13.9 to 14.7) |
| RSS at end (MiB) | 14.1 (14.0 to 14.6) | 14.3 (13.9 to 14.7) |
| RSS after the settle pause (MiB) | 14.1 (14.0 to 14.6) | 14.3 (13.9 to 14.7) |
| Broker read_bytes (MiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |
| Broker write_bytes per msg | 39 (38 to 39) | 39 (39 to 39) |
| cgroup block writes per msg | 0 (0 to 0) | 0 (0 to 0) |
| Device flushes (whole disk) | 0 (0 to 0) | 0 (0 to 0) |
| Bench client CPU (s) | 0.11 (0.11 to 0.12) | 0.11 (0.11 to 0.13) |

### idle-after: idle 2 s

| Metric | arteria | arteria-interval |
| --- | ---: | ---: |
| Broker CPU, average cores | 0.0000 (0.0000 to 0.0000) | 0.0000 (0.0000 to 0.0050) |
| RSS (MiB) | 13.0 (12.8 to 13.6) | 13.1 (12.9 to 13.3) |
| Threads | 5 (5 to 9) | 9 (9 to 10) |
| Broker write_bytes (KiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |

### idle-restarted: idle 2 s

| Metric | arteria | arteria-interval |
| --- | ---: | ---: |
| Broker CPU, average cores | 0.0000 (0.0000 to 0.0000) | 0.0000 (0.0000 to 0.0000) |
| RSS (MiB) | 13.7 (13.6 to 14.0) | 14.0 (13.9 to 14.0) |
| Threads | 3 (3 to 3) | 3 (3 to 3) |
| Broker write_bytes (KiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |

