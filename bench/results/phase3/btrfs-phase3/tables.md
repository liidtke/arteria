Each cell is the median of 3 runs, with the range in parentheses.

### Footprint

| Metric | arteria | arteria-interval |
| --- | ---: | ---: |
| Binary or image size (MB) | 3.2 (3.2 to 3.2) | 3.2 (3.2 to 3.2) |
| Start to first accepted connection, empty data (ms) | 18 (14 to 19) | 15 (14 to 17) |
| RabbitMQ's own reported start time (ms) | n/a | n/a |
| Start on the data left by the runs (ms) | 37 (35 to 41) | 36 (17 to 37) |
| Stop after the runs, SIGTERM to exit (ms) | 47 (40 to 50) | 49 (3 to 50) |
| Data on disk after the runs, apparent (MiB) | 16.2 (16.2 to 16.2) | 16.2 (16.2 to 16.2) |
| Data on disk after the runs, allocated (MiB) | 16.2 (16.2 to 16.2) | 16.2 (16.2 to 16.2) |

Arteria binary started directly (no systemd-run), empty data dir, 5 times: median 2.4 ms, min 2.3, max 8.7; RSS at that moment 5.1 MiB.

### idle-start: idle 2 s

| Metric | arteria | arteria-interval |
| --- | ---: | ---: |
| Broker CPU, average cores | 0.0000 (0.0000 to 0.0000) | 0.0000 (0.0000 to 0.0000) |
| RSS (MiB) | 5.2 (5.1 to 5.3) | 5.2 (5.2 to 5.3) |
| Threads | 3 (3 to 3) | 3 (3 to 3) |
| Broker write_bytes (KiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |

### mixed-warmup: publish+consume

800 mixed messages, bodies averaging 397 B, 2 publisher(s) x 256 unconfirmed, 4 consumers

| Metric | arteria | arteria-interval |
| --- | ---: | ---: |
| Published msg/s | 64,254 (37,809 to 73,381) | 187,747 (88,400 to 257,855) |
| Confirm latency p50 (ms) | 3.17 (2.15 to 3.37) | 0.77 (0.73 to 1.14) |
| Confirm latency p99 (ms) | 3.86 (3.66 to 5.60) | 2.11 (1.01 to 6.32) |
| Confirm latency p99.9 (ms) | 3.87 (3.67 to 7.35) | 2.11 (1.01 to 6.32) |
| Consumed msg/s | 64,243 (37,862 to 73,435) | 187,536 (88,452 to 255,558) |
| Wall time (s) | 0.01 (0.01 to 0.02) | 0.01 (0.00 to 0.01) |
| Broker CPU (s) | 0.01 (0.00 to 0.01) | 0.00 (0.00 to 0.00) |
| Broker CPU, average cores | 0.43 (0.00 to 0.91) | 0.00 (0.00 to 0.00) |
| Broker CPU-s per 100k msgs | 1.25 (0.00 to 1.25) | 0.00 (0.00 to 0.00) |
| RSS before (MiB) | 5.4 (5.3 to 5.5) | 5.4 (5.4 to 5.5) |
| RSS peak (MiB) | 6.8 (6.6 to 7.0) | 6.6 (6.5 to 6.6) |
| RSS at end (MiB) | 6.8 (6.6 to 7.0) | 6.6 (6.5 to 6.6) |
| RSS after the settle pause (MiB) | 6.8 (6.6 to 7.0) | 6.6 (6.5 to 6.6) |
| Broker read_bytes (MiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |
| Broker write_bytes per msg | 1,562 (1,556 to 1,659) | 860 (799 to 922) |
| cgroup block writes per msg | 1,562 (1,562 to 1,669) | 164 (92 to 205) |
| Device flushes (whole disk) | 10 (9 to 11) | 2 (1 to 2) |
| Bench client CPU (s) | 0.02 (0.02 to 0.05) | 0.03 (0.02 to 0.05) |

### mixed-steady: publish+consume

3500 mixed messages, bodies averaging 413 B, 2 publisher(s) x 256 unconfirmed, 4 consumers

| Metric | arteria | arteria-interval |
| --- | ---: | ---: |
| Published msg/s | 500 (500 to 500) | 500 (500 to 500) |
| Confirm latency p50 (ms) | 1.05 (0.99 to 1.06) | 0.05 (0.04 to 0.05) |
| Confirm latency p99 (ms) | 2.18 (2.12 to 2.59) | 0.87 (0.38 to 107.04) |
| Confirm latency p99.9 (ms) | 5.92 (5.88 to 6.22) | 2.01 (1.81 to 160.20) |
| Consumed msg/s | 500 (500 to 500) | 500 (500 to 500) |
| Wall time (s) | 7.00 (7.00 to 7.00) | 7.00 (7.00 to 7.00) |
| Broker CPU (s) | 0.34 (0.31 to 0.36) | 0.16 (0.16 to 0.20) |
| Broker CPU, average cores | 0.05 (0.04 to 0.05) | 0.02 (0.02 to 0.03) |
| Broker CPU-s per 100k msgs | 9.71 (8.86 to 10.29) | 4.57 (4.57 to 5.71) |
| RSS before (MiB) | 6.8 (6.6 to 6.8) | 6.6 (6.5 to 6.6) |
| RSS peak (MiB) | 8.0 (8.0 to 8.3) | 8.0 (8.0 to 8.1) |
| RSS at end (MiB) | 8.0 (8.0 to 8.3) | 8.0 (8.0 to 8.1) |
| RSS after the settle pause (MiB) | 8.0 (8.0 to 8.3) | 8.0 (8.0 to 8.1) |
| Broker read_bytes (MiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |
| Broker write_bytes per msg | 73,709 (69,503 to 76,676) | 3,802 (3,388 to 4,337) |
| cgroup block writes per msg | 77,819 (73,626 to 80,794) | 3,905 (3,497 to 4,456) |
| Device flushes (whole disk) | 3,532 (3,531 to 3,533) | 113 (107 to 116) |
| Bench client CPU (s) | 0.93 (0.71 to 1.18) | 0.99 (0.92 to 1.00) |

### mixed-burst: publish+consume

10000 mixed messages, bodies averaging 398 B, 2 publisher(s) x 256 unconfirmed, 4 consumers

| Metric | arteria | arteria-interval |
| --- | ---: | ---: |
| Published msg/s | 91,474 (80,466 to 95,343) | 350,834 (325,694 to 474,117) |
| Confirm latency p50 (ms) | 2.43 (2.40 to 3.22) | 0.58 (0.47 to 0.69) |
| Confirm latency p99 (ms) | 4.27 (4.25 to 4.36) | 1.35 (1.09 to 1.84) |
| Confirm latency p99.9 (ms) | 4.43 (4.35 to 4.66) | 1.54 (1.32 to 2.00) |
| Consumed msg/s | 91,475 (80,466 to 95,347) | 350,546 (325,329 to 473,169) |
| Wall time (s) | 0.11 (0.10 to 0.12) | 0.03 (0.02 to 0.03) |
| Broker CPU (s) | 0.06 (0.04 to 0.06) | 0.02 (0.02 to 0.03) |
| Broker CPU, average cores | 0.48 (0.38 to 0.55) | 0.95 (0.69 to 0.97) |
| Broker CPU-s per 100k msgs | 0.60 (0.40 to 0.60) | 0.20 (0.20 to 0.30) |
| RSS before (MiB) | 8.0 (8.0 to 8.3) | 8.0 (8.0 to 8.1) |
| RSS peak (MiB) | 11.2 (11.2 to 11.3) | 11.1 (10.9 to 11.1) |
| RSS at end (MiB) | 11.2 (11.2 to 11.3) | 11.1 (10.9 to 11.1) |
| RSS after the settle pause (MiB) | 11.2 (11.2 to 11.3) | 11.1 (10.9 to 11.1) |
| Broker read_bytes (MiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |
| Broker write_bytes per msg | 1,706 (1,599 to 1,708) | 706 (704 to 707) |
| cgroup block writes per msg | 1,703 (1,599 to 1,729) | 10 (9 to 12) |
| Device flushes (whole disk) | 92 (85 to 109) | 1 (1 to 1) |
| Bench client CPU (s) | 0.25 (0.21 to 0.26) | 0.27 (0.22 to 0.30) |

### mixed-backlog: publish+consume

10000 mixed messages, bodies averaging 398 B, 2 publisher(s) x 256 unconfirmed, 2 consumers

| Metric | arteria | arteria-interval |
| --- | ---: | ---: |
| Published msg/s | 97,323 (89,642 to 98,361) | 506,639 (373,958 to 609,653) |
| Confirm latency p50 (ms) | 2.28 (2.23 to 2.98) | 0.42 (0.36 to 0.46) |
| Confirm latency p99 (ms) | 3.95 (3.39 to 6.92) | 1.20 (1.03 to 6.84) |
| Confirm latency p99.9 (ms) | 4.10 (4.08 to 6.98) | 1.25 (1.07 to 7.22) |
| Consumed msg/s | 97,329 (89,592 to 98,366) | 506,524 (374,065 to 609,757) |
| Wall time (s) | 0.10 (0.10 to 0.11) | 0.02 (0.02 to 0.03) |
| Broker CPU (s) | 0.04 (0.04 to 0.05) | 0.02 (0.02 to 0.02) |
| Broker CPU, average cores | 0.39 (0.39 to 0.45) | 1.00 (0.74 to 1.25) |
| Broker CPU-s per 100k msgs | 0.40 (0.40 to 0.50) | 0.20 (0.20 to 0.20) |
| RSS before (MiB) | 11.2 (10.9 to 11.3) | 11.1 (10.9 to 11.1) |
| RSS peak (MiB) | 13.7 (13.0 to 13.9) | 13.2 (13.1 to 13.4) |
| RSS at end (MiB) | 13.7 (13.0 to 13.9) | 13.2 (13.1 to 13.4) |
| RSS after the settle pause (MiB) | 13.7 (13.0 to 13.9) | 13.2 (13.1 to 13.4) |
| Broker read_bytes (MiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |
| Broker write_bytes per msg | 1,661 (1,553 to 1,674) | 685 (682 to 686) |
| cgroup block writes per msg | 1,686 (1,593 to 1,697) | 8 (8 to 10) |
| Device flushes (whole disk) | 91 (85 to 103) | 1 (1 to 1) |
| Bench client CPU (s) | 0.22 (0.21 to 0.22) | 0.19 (0.15 to 0.21) |

### mixed-backlog: drain

5000 mixed messages, bodies averaging 398 B, 4 consumers draining the backlog

| Metric | arteria | arteria-interval |
| --- | ---: | ---: |
| Consumed msg/s | 350,889 (240,103 to 395,875) | 441,249 (381,696 to 490,247) |
| Wall time (s) | 0.02 (0.01 to 0.02) | 0.01 (0.01 to 0.01) |
| Broker CPU (s) | 0.02 (0.01 to 0.02) | 0.01 (0.01 to 0.01) |
| Broker CPU, average cores | 0.95 (0.83 to 1.25) | 0.83 (0.71 to 0.91) |
| Broker CPU-s per 100k msgs | 0.40 (0.20 to 0.40) | 0.20 (0.20 to 0.20) |
| RSS before (MiB) | 13.7 (13.0 to 13.9) | 13.2 (13.1 to 13.4) |
| RSS peak (MiB) | 15.1 (14.8 to 15.3) | 15.0 (14.9 to 15.0) |
| RSS at end (MiB) | 15.1 (14.8 to 15.3) | 15.0 (14.9 to 15.0) |
| RSS after the settle pause (MiB) | 15.1 (14.8 to 15.3) | 15.0 (14.9 to 15.0) |
| Broker read_bytes (MiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |
| Broker write_bytes per msg | 39 (37 to 54) | 38 (38 to 38) |
| cgroup block writes per msg | 0 (0 to 20) | 0 (0 to 0) |
| Device flushes (whole disk) | 0 (0 to 1) | 0 (0 to 0) |
| Bench client CPU (s) | 0.12 (0.09 to 0.13) | 0.10 (0.08 to 0.10) |

### idle-after: idle 2 s

| Metric | arteria | arteria-interval |
| --- | ---: | ---: |
| Broker CPU, average cores | 0.0000 (0.0000 to 0.0050) | 0.0000 (0.0000 to 0.0000) |
| RSS (MiB) | 14.1 (13.6 to 14.2) | 13.9 (13.8 to 14.2) |
| Threads | 6 (6 to 6) | 9 (9 to 10) |
| Broker write_bytes (KiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |

### idle-restarted: idle 2 s

| Metric | arteria | arteria-interval |
| --- | ---: | ---: |
| Broker CPU, average cores | 0.0000 (0.0000 to 0.0000) | 0.0000 (0.0000 to 0.0000) |
| RSS (MiB) | 13.8 (13.7 to 14.0) | 13.9 (13.8 to 14.0) |
| Threads | 3 (3 to 3) | 3 (3 to 3) |
| Broker write_bytes (KiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |

