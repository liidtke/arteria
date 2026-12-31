Each cell is the median of 3 runs, with the range in parentheses.

Broker limits: per broker/node cgroup: CPU 6 CPUs, memory 2048 MiB.

Cluster node data: a: /home/aldo/.cache/arteria-bench/data (/dev/nvme0n1p2[/@/home] btrfs); b: /media/Backup/podman-volume (/dev/sdb1 xfs); c: /media/Storage/arteria-bench (/dev/sdc1 ext4).

### Footprint

| Metric | arteria | arteria-interval | arteria-cluster |
| --- | ---: | ---: | ---: |
| Binary or image size (MB) | 3.3 (3.3 to 3.3) | 3.3 (3.3 to 3.3) | 3.3 (3.3 to 3.3) |
| Start to first accepted connection, empty data (ms) | 7 (7 to 15) | 9 (9 to 13) | 193 (186 to 197) |
| Broker-reported start time (ms) | n/a | n/a | n/a |
| Start on the data left by the runs (ms) | 29 (26 to 41) | 24 (22 to 32) | 159 (152 to 162) |
| Stop after the runs, SIGTERM to exit (ms) | 38 (10 to 49) | 46 (5 to 49) | 14 (13 to 30) |
| Data on disk after the runs, apparent (MiB) | 16.2 (16.2 to 16.2) | 16.2 (16.2 to 16.2) | 16.2 (16.2 to 16.2) |
| Data on disk after the runs, allocated (MiB) | 16.2 (16.2 to 16.2) | 16.2 (16.2 to 16.2) | 20.3 (20.2 to 20.8) |

Arteria binary started directly (no systemd-run), empty data dir, 5 times: median 4.2 ms, min 2.4, max 5.3; RSS at that moment 6.9 MiB.

### idle-start: idle 2 s

| Metric | arteria | arteria-interval | arteria-cluster |
| --- | ---: | ---: | ---: |
| Broker CPU, average cores | 0.0000 (0.0000 to 0.0000) | 0.0000 (0.0000 to 0.0000) | 0.0000 (0.0000 to 0.0000) |
| RSS (MiB) | 7.0 (6.9 to 7.0) | 6.9 (6.9 to 7.1) | 21.1 (20.9 to 21.1) |
| Threads | 3 (3 to 3) | 3 (3 to 3) | 9 (9 to 9) |
| Broker write_bytes (KiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |

### mixed-warmup: publish+consume

800 mixed messages, bodies averaging 397 B, 2 publisher(s) x 256 unconfirmed, 4 consumers

| Metric | arteria | arteria-interval | arteria-cluster |
| --- | ---: | ---: | ---: |
| Published msg/s | 43,793 (36,204 to 59,586) | 240,384 (129,650 to 266,270) | 209,520 (76,379 to 257,854) |
| Confirm latency p50 (ms) | 3.40 (3.28 to 3.72) | 0.64 (0.59 to 0.81) | 0.79 (0.61 to 0.91) |
| Confirm latency p99 (ms) | 5.21 (4.12 to 9.09) | 1.21 (1.20 to 4.43) | 1.83 (1.24 to 7.78) |
| Confirm latency p99.9 (ms) | 6.12 (4.13 to 9.10) | 1.21 (1.21 to 4.43) | 1.84 (1.24 to 7.78) |
| Consumed msg/s | 43,829 (36,210 to 59,603) | 239,124 (128,578 to 261,363) | 210,081 (75,550 to 257,616) |
| Wall time (s) | 0.02 (0.01 to 0.03) | 0.00 (0.00 to 0.01) | 0.00 (0.00 to 0.01) |
| Broker CPU (s) | 0.00 (0.00 to 0.01) | 0.00 (0.00 to 0.01) | 0.01 (0.00 to 0.02) |
| Broker CPU, average cores | 0.00 (0.00 to 0.40) | 0.00 (0.00 to 2.50) | 2.50 (0.00 to 6.67) |
| Broker CPU-s per 100k msgs | 0.00 (0.00 to 1.25) | 0.00 (0.00 to 1.25) | 1.25 (0.00 to 2.50) |
| RSS before (MiB) | 7.2 (7.2 to 7.2) | 7.2 (7.2 to 7.3) | 21.5 (21.5 to 21.6) |
| RSS peak (MiB) | 8.6 (8.5 to 8.7) | 8.2 (8.2 to 8.3) | 23.2 (23.2 to 23.9) |
| RSS at end (MiB) | 8.6 (8.5 to 8.7) | 8.2 (8.2 to 8.3) | 23.2 (23.2 to 23.9) |
| RSS after the settle pause (MiB) | 8.6 (8.5 to 8.7) | 8.2 (8.2 to 8.3) | 23.2 (23.2 to 23.9) |
| Broker read_bytes (MiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |
| Broker write_bytes per msg | 1,705 (1,684 to 1,766) | 881 (845 to 906) | 799 (799 to 804) |
| cgroup block writes per msg | 1,720 (1,700 to 1,782) | 200 (179 to 225) | 118 (105 to 145) |
| Device flushes (whole disk) | 11 (11 to 12) | 2 (1 to 2) | 3 (3 to 3) |
| Bench client CPU (s) | 0.03 (0.02 to 0.07) | 0.02 (0.02 to 0.02) | 0.03 (0.02 to 0.06) |

### mixed-steady: publish+consume

3500 mixed messages, bodies averaging 413 B, 2 publisher(s) x 256 unconfirmed, 4 consumers

| Metric | arteria | arteria-interval | arteria-cluster |
| --- | ---: | ---: | ---: |
| Published msg/s | 500 (500 to 500) | 500 (500 to 500) | 500 (500 to 500) |
| Confirm latency p50 (ms) | 1.07 (1.06 to 3.79) | 0.05 (0.05 to 0.06) | 0.07 (0.07 to 0.07) |
| Confirm latency p99 (ms) | 2.88 (1.73 to 9.51) | 0.14 (0.13 to 5.68) | 0.19 (0.18 to 4.04) |
| Confirm latency p99.9 (ms) | 10.97 (5.07 to 33.30) | 0.19 (0.18 to 10.71) | 32.68 (24.26 to 35.83) |
| Consumed msg/s | 500 (500 to 500) | 500 (500 to 500) | 500 (500 to 500) |
| Wall time (s) | 7.00 (7.00 to 7.00) | 7.00 (7.00 to 7.00) | 7.00 (7.00 to 7.00) |
| Broker CPU (s) | 0.39 (0.37 to 0.43) | 0.21 (0.20 to 0.21) | 0.32 (0.32 to 0.36) |
| Broker CPU, average cores | 0.06 (0.05 to 0.06) | 0.03 (0.03 to 0.03) | 0.05 (0.05 to 0.05) |
| Broker CPU-s per 100k msgs | 11.14 (10.57 to 12.29) | 6.00 (5.71 to 6.00) | 9.14 (9.14 to 10.29) |
| RSS before (MiB) | 8.5 (8.4 to 8.5) | 8.2 (8.2 to 8.3) | 23.2 (23.0 to 23.7) |
| RSS peak (MiB) | 9.4 (9.2 to 9.4) | 9.3 (9.2 to 9.3) | 24.4 (24.3 to 24.8) |
| RSS at end (MiB) | 9.4 (9.2 to 9.4) | 9.3 (9.2 to 9.3) | 24.4 (24.3 to 24.8) |
| RSS after the settle pause (MiB) | 9.4 (9.2 to 9.4) | 9.3 (9.2 to 9.3) | 24.4 (24.3 to 24.8) |
| Broker read_bytes (MiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |
| Broker write_bytes per msg | 68,881 (58,755 to 79,247) | 4,039 (3,686 to 4,604) | 3,167 (3,141 to 3,470) |
| cgroup block writes per msg | 72,970 (61,431 to 83,522) | 4,140 (3,812 to 4,707) | 3,609 (3,539 to 3,859) |
| Device flushes (whole disk) | 3,523 (2,309 to 3,553) | 117 (113 to 122) | 650 (640 to 652) |
| Bench client CPU (s) | 0.99 (0.93 to 1.32) | 1.08 (0.98 to 1.09) | 1.11 (0.99 to 1.13) |

### mixed-burst: publish+consume

10000 mixed messages, bodies averaging 398 B, 2 publisher(s) x 256 unconfirmed, 4 consumers

| Metric | arteria | arteria-interval | arteria-cluster |
| --- | ---: | ---: | ---: |
| Published msg/s | 88,093 (86,260 to 91,582) | 274,137 (267,559 to 360,066) | 374,332 (263,931 to 416,673) |
| Confirm latency p50 (ms) | 2.54 (2.31 to 2.64) | 0.56 (0.54 to 0.67) | 0.46 (0.46 to 0.50) |
| Confirm latency p99 (ms) | 4.05 (4.04 to 7.39) | 7.40 (3.49 to 9.78) | 4.21 (1.40 to 12.12) |
| Confirm latency p99.9 (ms) | 4.55 (4.08 to 7.45) | 7.47 (3.97 to 10.18) | 4.73 (1.45 to 12.17) |
| Consumed msg/s | 88,079 (86,267 to 91,603) | 273,974 (267,345 to 360,215) | 374,177 (263,732 to 416,423) |
| Wall time (s) | 0.11 (0.11 to 0.12) | 0.04 (0.03 to 0.04) | 0.03 (0.02 to 0.04) |
| Broker CPU (s) | 0.05 (0.04 to 0.05) | 0.02 (0.02 to 0.03) | 0.06 (0.06 to 0.06) |
| Broker CPU, average cores | 0.43 (0.37 to 0.44) | 0.71 (0.54 to 0.79) | 2.22 (1.58 to 2.50) |
| Broker CPU-s per 100k msgs | 0.50 (0.40 to 0.50) | 0.20 (0.20 to 0.30) | 0.60 (0.60 to 0.60) |
| RSS before (MiB) | 9.4 (9.2 to 9.4) | 9.3 (9.2 to 9.3) | 24.4 (24.3 to 24.8) |
| RSS peak (MiB) | 11.3 (11.3 to 11.5) | 11.0 (11.0 to 11.1) | 27.0 (26.7 to 27.4) |
| RSS at end (MiB) | 11.3 (11.3 to 11.5) | 11.0 (11.0 to 11.1) | 27.0 (26.7 to 27.4) |
| RSS after the settle pause (MiB) | 11.3 (11.3 to 11.5) | 11.0 (11.0 to 11.1) | 27.0 (26.7 to 27.4) |
| Broker read_bytes (MiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |
| Broker write_bytes per msg | 1,678 (1,591 to 1,769) | 706 (701 to 707) | 705 (701 to 706) |
| cgroup block writes per msg | 1,677 (1,612 to 1,774) | 10 (5 to 13) | 10 (5 to 11) |
| Device flushes (whole disk) | 101 (89 to 104) | 1 (1 to 1) | 3 (3 to 3) |
| Bench client CPU (s) | 0.29 (0.27 to 0.32) | 0.28 (0.25 to 0.32) | 0.31 (0.31 to 0.34) |

### mixed-backlog: publish+consume

10000 mixed messages, bodies averaging 398 B, 2 publisher(s) x 256 unconfirmed, 2 consumers

| Metric | arteria | arteria-interval | arteria-cluster |
| --- | ---: | ---: | ---: |
| Published msg/s | 98,505 (86,715 to 109,999) | 517,278 (210,017 to 542,865) | 399,507 (256,943 to 494,178) |
| Confirm latency p50 (ms) | 2.22 (2.16 to 2.81) | 0.35 (0.34 to 0.39) | 0.40 (0.39 to 0.46) |
| Confirm latency p99 (ms) | 3.82 (3.31 to 10.40) | 1.10 (1.10 to 21.16) | 6.52 (1.07 to 16.13) |
| Confirm latency p99.9 (ms) | 3.87 (3.51 to 10.44) | 1.26 (1.13 to 21.26) | 6.56 (1.11 to 16.73) |
| Consumed msg/s | 98,508 (86,727 to 109,995) | 516,181 (209,989 to 542,396) | 401,934 (256,892 to 495,863) |
| Wall time (s) | 0.10 (0.09 to 0.12) | 0.02 (0.02 to 0.05) | 0.03 (0.02 to 0.04) |
| Broker CPU (s) | 0.04 (0.04 to 0.04) | 0.02 (0.01 to 0.02) | 0.05 (0.04 to 0.06) |
| Broker CPU, average cores | 0.39 (0.34 to 0.44) | 0.53 (0.42 to 1.00) | 1.90 (1.50 to 1.92) |
| Broker CPU-s per 100k msgs | 0.40 (0.40 to 0.40) | 0.20 (0.10 to 0.20) | 0.50 (0.40 to 0.60) |
| RSS before (MiB) | 11.3 (11.0 to 11.5) | 11.0 (10.7 to 11.1) | 27.0 (26.7 to 27.4) |
| RSS peak (MiB) | 12.7 (11.9 to 12.8) | 11.9 (11.8 to 12.2) | 28.3 (28.2 to 28.6) |
| RSS at end (MiB) | 12.7 (11.9 to 12.8) | 11.9 (11.8 to 12.2) | 28.3 (28.2 to 28.6) |
| RSS after the settle pause (MiB) | 12.7 (11.9 to 12.8) | 11.9 (11.8 to 12.2) | 28.3 (28.2 to 28.7) |
| Broker read_bytes (MiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |
| Broker write_bytes per msg | 1,634 (1,181 to 1,670) | 683 (682 to 686) | 685 (682 to 686) |
| cgroup block writes per msg | 1,662 (1,206 to 1,685) | 12 (5 to 14) | 9 (6 to 12) |
| Device flushes (whole disk) | 93 (81 to 106) | 1 (1 to 1) | 3 (3 to 3) |
| Bench client CPU (s) | 0.18 (0.18 to 0.20) | 0.21 (0.20 to 0.22) | 0.22 (0.21 to 0.23) |

### mixed-backlog: drain

5000 mixed messages, bodies averaging 398 B, 4 consumers draining the backlog

| Metric | arteria | arteria-interval | arteria-cluster |
| --- | ---: | ---: | ---: |
| Consumed msg/s | 544,204 (308,728 to 610,502) | 537,706 (499,910 to 566,474) | 591,636 (418,967 to 649,061) |
| Wall time (s) | 0.01 (0.01 to 0.02) | 0.01 (0.01 to 0.01) | 0.01 (0.01 to 0.01) |
| Broker CPU (s) | 0.01 (0.00 to 0.01) | 0.01 (0.00 to 0.01) | 0.02 (0.01 to 0.03) |
| Broker CPU, average cores | 0.62 (0.00 to 0.91) | 1.00 (0.00 to 1.11) | 1.67 (1.25 to 3.33) |
| Broker CPU-s per 100k msgs | 0.20 (0.00 to 0.20) | 0.20 (0.00 to 0.20) | 0.40 (0.20 to 0.60) |
| RSS before (MiB) | 12.7 (11.9 to 12.8) | 11.9 (11.8 to 12.2) | 28.3 (28.0 to 28.7) |
| RSS peak (MiB) | 13.9 (13.9 to 14.4) | 13.7 (13.4 to 13.7) | 30.3 (30.1 to 30.6) |
| RSS at end (MiB) | 13.9 (13.9 to 14.4) | 13.7 (13.4 to 13.7) | 30.3 (30.1 to 30.6) |
| RSS after the settle pause (MiB) | 13.9 (13.9 to 14.4) | 13.7 (13.4 to 13.7) | 30.3 (30.1 to 30.6) |
| Broker read_bytes (MiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |
| Broker write_bytes per msg | 36 (35 to 38) | 37 (34 to 37) | 36 (35 to 38) |
| cgroup block writes per msg | 0 (0 to 0) | 0 (0 to 0) | 0 (0 to 0) |
| Device flushes (whole disk) | 0 (0 to 0) | 0 (0 to 0) | 0 (0 to 0) |
| Bench client CPU (s) | 0.11 (0.09 to 0.12) | 0.09 (0.09 to 0.10) | 0.11 (0.10 to 0.11) |

### idle-after: idle 2 s

| Metric | arteria | arteria-interval | arteria-cluster |
| --- | ---: | ---: | ---: |
| Broker CPU, average cores | 0.0000 (0.0000 to 0.0050) | 0.0000 (0.0000 to 0.0000) | 0.0000 (0.0000 to 0.0050) |
| RSS (MiB) | 13.4 (12.9 to 14.5) | 13.0 (12.9 to 13.2) | 30.1 (29.9 to 30.5) |
| Threads | 7 (5 to 8) | 8 (8 to 9) | 14 (14 to 14) |
| Broker write_bytes (KiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |

### idle-restarted: idle 2 s

| Metric | arteria | arteria-interval | arteria-cluster |
| --- | ---: | ---: | ---: |
| Broker CPU, average cores | 0.0000 (0.0000 to 0.0000) | 0.0000 (0.0000 to 0.0000) | 0.0000 (0.0000 to 0.0050) |
| RSS (MiB) | 11.1 (11.1 to 11.3) | 11.3 (11.1 to 11.3) | 28.8 (28.5 to 28.9) |
| Threads | 3 (3 to 3) | 3 (3 to 3) | 9 (9 to 9) |
| Broker write_bytes (KiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |

