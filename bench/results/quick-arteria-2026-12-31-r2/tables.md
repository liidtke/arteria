Each cell is the median of 3 runs, with the range in parentheses.

Broker limits: per broker/node cgroup: CPU 6 CPUs, memory 2048 MiB.

Cluster node data: a: /home/aldo/.cache/arteria-bench/data (/dev/nvme0n1p2[/@/home] btrfs); b: /media/Backup/podman-volume (/dev/sdb1 xfs); c: /media/Storage/arteria-bench (/dev/sdc1 ext4).

### Footprint

| Metric | arteria | arteria-interval | arteria-cluster |
| --- | ---: | ---: | ---: |
| Binary or image size (MB) | 4.5 (4.5 to 4.5) | 4.5 (4.5 to 4.5) | 4.5 (4.5 to 4.5) |
| Start to first accepted connection, empty data (ms) | 9 (7 to 19) | 9 (7 to 13) | 204 (166 to 391) |
| Broker-reported start time (ms) | n/a | n/a | n/a |
| Start on the data left by the runs (ms) | 26 (20 to 31) | 34 (28 to 36) | 164 (164 to 168) |
| Stop after the runs, SIGTERM to exit (ms) | 41 (25 to 41) | 39 (38 to 45) | 28 (15 to 43) |
| Data on disk after the runs, apparent (MiB) | 16.2 (16.2 to 16.2) | 16.2 (16.2 to 16.2) | 16.2 (16.2 to 16.2) |
| Data on disk after the runs, allocated (MiB) | 16.3 (16.3 to 16.3) | 16.3 (16.3 to 16.3) | 18.0 (17.9 to 19.0) |

Arteria binary started directly (no systemd-run), empty data dir, 5 times: median 4.6 ms, min 4.5, max 4.7; RSS at that moment 5.8 MiB.

### idle-start: idle 2 s

| Metric | arteria | arteria-interval | arteria-cluster |
| --- | ---: | ---: | ---: |
| Broker CPU, average cores | 0.0000 (0.0000 to 0.0000) | 0.0000 (0.0000 to 0.0000) | 0.0000 (0.0000 to 0.0000) |
| RSS (MiB) | 7.6 (7.6 to 7.8) | 7.6 (7.6 to 7.9) | 27.6 (25.2 to 29.4) |
| Threads | 4 (4 to 4) | 4 (4 to 4) | 12 (12 to 12) |
| Broker write_bytes (KiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |

### mixed-warmup: publish+consume

800 mixed messages, bodies averaging 397 B, 2 publisher(s) x 256 unconfirmed, 4 consumers

| Metric | arteria | arteria-interval | arteria-cluster |
| --- | ---: | ---: | ---: |
| Published msg/s | 46,856 (40,549 to 74,991) | 294,671 (272,013 to 325,951) | 213,222 (204,742 to 307,023) |
| Confirm latency p50 (ms) | 2.96 (2.86 to 3.13) | 0.63 (0.52 to 0.65) | 0.53 (0.47 to 0.63) |
| Confirm latency p99 (ms) | 4.32 (3.05 to 10.97) | 1.13 (0.84 to 1.14) | 1.19 (1.12 to 1.26) |
| Confirm latency p99.9 (ms) | 6.64 (3.05 to 10.97) | 1.14 (0.85 to 1.15) | 1.45 (1.27 to 1.77) |
| Consumed msg/s | 46,442 (40,304 to 74,791) | 294,892 (272,849 to 322,690) | 212,528 (205,191 to 307,717) |
| Wall time (s) | 0.02 (0.01 to 0.02) | 0.00 (0.00 to 0.00) | 0.00 (0.00 to 0.00) |
| Broker CPU (s) | 0.01 (0.00 to 0.01) | 0.01 (0.01 to 0.01) | 0.01 (0.00 to 0.02) |
| Broker CPU, average cores | 0.45 (0.00 to 0.59) | 3.33 (3.33 to 3.33) | 2.50 (0.00 to 5.00) |
| Broker CPU-s per 100k msgs | 1.25 (0.00 to 1.25) | 1.25 (1.25 to 1.25) | 1.25 (0.00 to 2.50) |
| RSS before (MiB) | 10.0 (7.9 to 10.1) | 10.0 (8.0 to 10.2) | 30.1 (27.9 to 31.8) |
| RSS peak (MiB) | 10.8 (10.7 to 10.9) | 10.6 (10.6 to 10.7) | 32.7 (30.6 to 34.3) |
| RSS at end (MiB) | 10.8 (10.7 to 10.9) | 10.6 (10.6 to 10.7) | 32.7 (30.6 to 34.3) |
| RSS after the settle pause (MiB) | 10.8 (10.8 to 10.9) | 10.8 (10.8 to 10.9) | 32.9 (30.7 to 34.5) |
| Broker read_bytes (MiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |
| Broker write_bytes per msg | 1,485 (1,321 to 1,510) | 876 (860 to 881) | 824 (824 to 886) |
| cgroup block writes per msg | 1,480 (1,311 to 1,516) | 174 (169 to 195) | 133 (124 to 161) |
| Device flushes (whole disk) | 7 (7 to 8) | 1 (1 to 1) | 5 (1 to 7) |
| Bench client CPU (s) | 0.05 (0.02 to 0.07) | 0.01 (0.01 to 0.02) | 0.02 (0.02 to 0.02) |

### mixed-steady: publish+consume

3500 mixed messages, bodies averaging 413 B, 2 publisher(s) x 256 unconfirmed, 4 consumers

| Metric | arteria | arteria-interval | arteria-cluster |
| --- | ---: | ---: | ---: |
| Published msg/s | 500 (500 to 500) | 500 (500 to 500) | 500 (485 to 500) |
| Confirm latency p50 (ms) | 1.06 (1.06 to 1.06) | 0.03 (0.03 to 0.04) | 0.06 (0.05 to 0.07) |
| Confirm latency p99 (ms) | 1.48 (1.46 to 1.71) | 0.10 (0.10 to 0.11) | 283.74 (228.77 to 292.29) |
| Confirm latency p99.9 (ms) | 5.73 (4.83 to 9.27) | 0.17 (0.15 to 0.17) | 345.55 (281.08 to 397.54) |
| Consumed msg/s | 500 (500 to 500) | 500 (500 to 500) | 500 (485 to 500) |
| Wall time (s) | 7.00 (7.00 to 7.00) | 7.00 (7.00 to 7.00) | 7.00 (7.00 to 7.22) |
| Broker CPU (s) | 0.34 (0.34 to 0.36) | 0.30 (0.29 to 0.31) | 0.32 (0.31 to 0.35) |
| Broker CPU, average cores | 0.05 (0.05 to 0.05) | 0.04 (0.04 to 0.04) | 0.05 (0.04 to 0.05) |
| Broker CPU-s per 100k msgs | 9.71 (9.71 to 10.29) | 8.57 (8.29 to 8.86) | 9.14 (8.86 to 10.00) |
| RSS before (MiB) | 10.8 (10.8 to 10.9) | 10.8 (10.8 to 10.9) | 32.9 (30.7 to 34.5) |
| RSS peak (MiB) | 12.5 (11.9 to 12.6) | 12.4 (12.3 to 12.4) | 35.1 (31.7 to 35.5) |
| RSS at end (MiB) | 12.5 (11.9 to 12.6) | 12.4 (12.3 to 12.4) | 35.1 (31.7 to 35.5) |
| RSS after the settle pause (MiB) | 12.5 (11.9 to 12.6) | 12.4 (12.3 to 12.4) | 35.1 (31.7 to 35.5) |
| Broker read_bytes (MiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |
| Broker write_bytes per msg | 72,889 (72,060 to 73,296) | 5,920 (5,825 to 6,522) | 4,356 (3,786 to 4,390) |
| cgroup block writes per msg | 76,861 (76,058 to 77,279) | 5,916 (5,808 to 6,493) | 4,867 (4,315 to 4,930) |
| Device flushes (whole disk) | 3,519 (3,501 to 3,520) | 126 (106 to 134) | 749 (746 to 815) |
| Bench client CPU (s) | 1.15 (1.13 to 1.49) | 1.23 (1.20 to 1.32) | 1.27 (1.22 to 1.27) |

### mixed-burst: publish+consume

10000 mixed messages, bodies averaging 398 B, 2 publisher(s) x 256 unconfirmed, 4 consumers

| Metric | arteria | arteria-interval | arteria-cluster |
| --- | ---: | ---: | ---: |
| Published msg/s | 97,909 (97,661 to 99,585) | 418,560 (395,835 to 439,214) | 341,516 (315,098 to 390,342) |
| Confirm latency p50 (ms) | 2.37 (2.36 to 2.42) | 0.43 (0.43 to 0.45) | 0.47 (0.44 to 0.49) |
| Confirm latency p99 (ms) | 3.87 (3.58 to 4.31) | 2.08 (1.24 to 2.08) | 1.98 (1.71 to 5.72) |
| Confirm latency p99.9 (ms) | 3.93 (3.62 to 4.33) | 2.13 (1.45 to 2.59) | 2.45 (1.97 to 5.74) |
| Consumed msg/s | 97,828 (97,662 to 99,572) | 418,433 (413,206 to 439,207) | 341,539 (320,864 to 390,554) |
| Wall time (s) | 0.10 (0.10 to 0.10) | 0.02 (0.02 to 0.03) | 0.03 (0.03 to 0.03) |
| Broker CPU (s) | 0.04 (0.04 to 0.05) | 0.02 (0.02 to 0.03) | 0.05 (0.05 to 0.07) |
| Broker CPU, average cores | 0.40 (0.39 to 0.49) | 0.87 (0.80 to 1.25) | 1.92 (1.67 to 2.19) |
| Broker CPU-s per 100k msgs | 0.40 (0.40 to 0.50) | 0.20 (0.20 to 0.30) | 0.50 (0.50 to 0.70) |
| RSS before (MiB) | 12.5 (11.9 to 12.6) | 12.4 (12.3 to 12.4) | 35.1 (31.7 to 35.5) |
| RSS peak (MiB) | 14.3 (13.9 to 14.8) | 14.7 (14.6 to 14.8) | 35.1 (32.6 to 35.8) |
| RSS at end (MiB) | 14.3 (13.9 to 14.8) | 14.7 (14.6 to 14.8) | 35.1 (32.6 to 35.8) |
| RSS after the settle pause (MiB) | 14.3 (13.9 to 14.8) | 14.7 (14.6 to 14.8) | 35.1 (32.6 to 35.8) |
| Broker read_bytes (MiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |
| Broker write_bytes per msg | 1,619 (1,602 to 1,624) | 708 (707 to 710) | 713 (712 to 720) |
| cgroup block writes per msg | 1,617 (1,597 to 1,619) | 11 (11 to 14) | 19 (13 to 22) |
| Device flushes (whole disk) | 83 (80 to 86) | 1 (1 to 1) | 7 (5 to 8) |
| Bench client CPU (s) | 0.22 (0.22 to 0.25) | 0.18 (0.17 to 0.21) | 0.24 (0.23 to 0.27) |

### mixed-backlog: publish+consume

10000 mixed messages, bodies averaging 398 B, 2 publisher(s) x 256 unconfirmed, 2 consumers

| Metric | arteria | arteria-interval | arteria-cluster |
| --- | ---: | ---: | ---: |
| Published msg/s | 108,574 (104,924 to 111,485) | 438,397 (356,523 to 516,320) | 259,312 (248,566 to 343,809) |
| Confirm latency p50 (ms) | 2.15 (2.14 to 2.16) | 0.34 (0.33 to 0.34) | 0.44 (0.37 to 0.51) |
| Confirm latency p99 (ms) | 3.52 (3.34 to 5.18) | 5.84 (1.21 to 7.10) | 8.41 (1.76 to 8.74) |
| Confirm latency p99.9 (ms) | 3.58 (3.43 to 5.26) | 5.99 (1.52 to 7.40) | 8.42 (2.48 to 9.41) |
| Consumed msg/s | 108,583 (104,898 to 111,492) | 432,180 (361,019 to 516,313) | 259,756 (248,677 to 368,083) |
| Wall time (s) | 0.09 (0.09 to 0.10) | 0.02 (0.02 to 0.03) | 0.04 (0.03 to 0.04) |
| Broker CPU (s) | 0.04 (0.03 to 0.04) | 0.02 (0.01 to 0.02) | 0.05 (0.04 to 0.05) |
| Broker CPU, average cores | 0.42 (0.33 to 0.44) | 0.71 (0.42 to 1.00) | 1.25 (1.03 to 1.67) |
| Broker CPU-s per 100k msgs | 0.40 (0.30 to 0.40) | 0.20 (0.10 to 0.20) | 0.50 (0.40 to 0.50) |
| RSS before (MiB) | 14.3 (13.9 to 14.8) | 14.7 (14.6 to 14.8) | 35.1 (32.6 to 35.8) |
| RSS peak (MiB) | 15.1 (15.1 to 15.4) | 15.9 (15.6 to 16.0) | 36.4 (34.1 to 37.5) |
| RSS at end (MiB) | 15.1 (15.1 to 15.4) | 15.9 (15.6 to 16.0) | 36.4 (34.1 to 37.5) |
| RSS after the settle pause (MiB) | 15.1 (15.1 to 15.4) | 16.0 (15.6 to 16.0) | 36.4 (34.2 to 37.6) |
| Broker read_bytes (MiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |
| Broker write_bytes per msg | 1,552 (1,543 to 1,554) | 688 (685 to 691) | 694 (689 to 694) |
| cgroup block writes per msg | 1,569 (1,557 to 1,577) | 11 (10 to 14) | 15 (12 to 16) |
| Device flushes (whole disk) | 81 (81 to 83) | 1 (1 to 1) | 7 (6 to 7) |
| Bench client CPU (s) | 0.18 (0.16 to 0.18) | 0.18 (0.16 to 0.18) | 0.18 (0.18 to 0.21) |

### mixed-backlog: drain

5000 mixed messages, bodies averaging 398 B, 4 consumers draining the backlog

| Metric | arteria | arteria-interval | arteria-cluster |
| --- | ---: | ---: | ---: |
| Consumed msg/s | 521,925 (507,865 to 539,640) | 474,007 (456,794 to 517,254) | 496,723 (445,545 to 522,170) |
| Wall time (s) | 0.01 (0.01 to 0.01) | 0.01 (0.01 to 0.01) | 0.01 (0.01 to 0.01) |
| Broker CPU (s) | 0.01 (0.00 to 0.02) | 0.01 (0.00 to 0.01) | 0.01 (0.00 to 0.01) |
| Broker CPU, average cores | 1.00 (0.00 to 1.67) | 0.91 (0.00 to 1.00) | 1.00 (0.00 to 1.00) |
| Broker CPU-s per 100k msgs | 0.20 (0.00 to 0.40) | 0.20 (0.00 to 0.20) | 0.20 (0.00 to 0.20) |
| RSS before (MiB) | 15.1 (15.1 to 15.4) | 16.0 (15.6 to 16.1) | 36.5 (34.2 to 37.6) |
| RSS peak (MiB) | 16.9 (16.8 to 17.5) | 17.8 (17.4 to 17.9) | 38.7 (36.1 to 38.8) |
| RSS at end (MiB) | 16.9 (16.8 to 17.5) | 17.8 (17.4 to 17.9) | 38.7 (36.1 to 38.8) |
| RSS after the settle pause (MiB) | 16.9 (16.8 to 17.5) | 17.8 (17.4 to 17.9) | 38.7 (36.1 to 38.8) |
| Broker read_bytes (MiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |
| Broker write_bytes per msg | 34 (33 to 37) | 36 (32 to 37) | 39 (38 to 40) |
| cgroup block writes per msg | 0 (0 to 0) | 0 (0 to 0) | 0 (0 to 0) |
| Device flushes (whole disk) | 0 (0 to 0) | 0 (0 to 0) | 0 (0 to 0) |
| Bench client CPU (s) | 0.07 (0.06 to 0.07) | 0.06 (0.06 to 0.07) | 0.06 (0.06 to 0.07) |

### idle-after: idle 2 s

| Metric | arteria | arteria-interval | arteria-cluster |
| --- | ---: | ---: | ---: |
| Broker CPU, average cores | 0.0000 (0.0000 to 0.0050) | 0.0000 (0.0000 to 0.0000) | 0.0000 (0.0000 to 0.0000) |
| RSS (MiB) | 16.9 (16.8 to 17.5) | 17.8 (17.4 to 17.9) | 38.7 (36.1 to 38.8) |
| Threads | 6 (6 to 6) | 28 (28 to 29) | 42 (41 to 42) |
| Broker write_bytes (KiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |

### idle-restarted: idle 2 s

| Metric | arteria | arteria-interval | arteria-cluster |
| --- | ---: | ---: | ---: |
| Broker CPU, average cores | 0.0000 (0.0000 to 0.0000) | 0.0000 (0.0000 to 0.0000) | 0.0000 (0.0000 to 0.0000) |
| RSS (MiB) | 13.2 (12.9 to 13.5) | 14.2 (14.2 to 14.3) | 38.7 (36.2 to 39.1) |
| Threads | 4 (4 to 4) | 4 (4 to 4) | 12 (12 to 12) |
| Broker write_bytes (KiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |

