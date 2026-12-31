Each cell is the median of 3 runs, with the range in parentheses.

Broker limits: per broker/node cgroup: CPU 6 CPUs, memory 2048 MiB.

Cluster node data: a: /home/aldo/.cache/arteria-bench/data (/dev/nvme0n1p2[/@/home] btrfs); b: /media/Backup/podman-volume (/dev/sdb1 xfs); c: /media/Storage/arteria-bench (/dev/sdc1 ext4).

### Footprint

| Metric | arteria | arteria-interval | arteria-cluster |
| --- | ---: | ---: | ---: |
| Binary or image size (MB) | 3.4 (3.4 to 3.4) | 3.4 (3.4 to 3.4) | 3.4 (3.4 to 3.4) |
| Start to first accepted connection, empty data (ms) | 7 (7 to 21) | 9 (7 to 22) | 182 (176 to 385) |
| Broker-reported start time (ms) | n/a | n/a | n/a |
| Start on the data left by the runs (ms) | 19 (19 to 32) | 36 (26 to 40) | 161 (154 to 288) |
| Stop after the runs, SIGTERM to exit (ms) | 4 (2 to 34) | 38 (35 to 49) | 36 (13 to 51) |
| Data on disk after the runs, apparent (MiB) | 16.2 (16.2 to 16.2) | 16.2 (16.2 to 16.2) | 16.2 (16.2 to 16.2) |
| Data on disk after the runs, allocated (MiB) | 16.2 (16.2 to 16.2) | 16.2 (16.2 to 16.2) | 20.8 (20.7 to 20.9) |

Arteria binary started directly (no systemd-run), empty data dir, 5 times: median 4.5 ms, min 2.5, max 9.1; RSS at that moment 4.9 MiB.

### idle-start: idle 2 s

| Metric | arteria | arteria-interval | arteria-cluster |
| --- | ---: | ---: | ---: |
| Broker CPU, average cores | 0.0000 (0.0000 to 0.0000) | 0.0000 (0.0000 to 0.0000) | 0.0000 (0.0000 to 0.0000) |
| RSS (MiB) | 7.1 (7.0 to 7.1) | 7.0 (6.9 to 7.1) | 21.2 (21.2 to 21.3) |
| Threads | 3 (3 to 3) | 3 (3 to 3) | 9 (9 to 9) |
| Broker write_bytes (KiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |

### mixed-warmup: publish+consume

800 mixed messages, bodies averaging 397 B, 2 publisher(s) x 256 unconfirmed, 4 consumers

| Metric | arteria | arteria-interval | arteria-cluster |
| --- | ---: | ---: | ---: |
| Published msg/s | 60,918 (40,884 to 73,847) | 207,506 (201,425 to 274,582) | 241,565 (221,159 to 259,373) |
| Confirm latency p50 (ms) | 2.90 (2.71 to 3.17) | 0.85 (0.73 to 0.93) | 0.67 (0.57 to 0.92) |
| Confirm latency p99 (ms) | 5.02 (3.33 to 5.32) | 1.47 (1.09 to 1.72) | 1.44 (1.32 to 1.54) |
| Confirm latency p99.9 (ms) | 5.32 (3.39 to 5.91) | 1.48 (1.09 to 1.72) | 1.45 (1.34 to 1.55) |
| Consumed msg/s | 60,928 (40,924 to 73,895) | 206,564 (201,006 to 270,886) | 245,499 (223,425 to 258,316) |
| Wall time (s) | 0.01 (0.01 to 0.02) | 0.00 (0.00 to 0.00) | 0.00 (0.00 to 0.01) |
| Broker CPU (s) | 0.01 (0.00 to 0.01) | 0.00 (0.00 to 0.01) | 0.01 (0.00 to 0.02) |
| Broker CPU, average cores | 0.45 (0.00 to 0.77) | 0.00 (0.00 to 2.50) | 2.00 (0.00 to 5.00) |
| Broker CPU-s per 100k msgs | 1.25 (0.00 to 1.25) | 0.00 (0.00 to 1.25) | 1.25 (0.00 to 2.50) |
| RSS before (MiB) | 7.3 (7.3 to 7.3) | 7.2 (7.1 to 7.3) | 21.7 (21.5 to 21.7) |
| RSS peak (MiB) | 8.7 (8.7 to 8.8) | 8.3 (8.2 to 8.4) | 23.9 (23.6 to 24.2) |
| RSS at end (MiB) | 8.7 (8.7 to 8.8) | 8.3 (8.2 to 8.4) | 23.9 (23.6 to 24.2) |
| RSS after the settle pause (MiB) | 8.7 (8.7 to 8.8) | 8.3 (8.3 to 8.4) | 23.9 (23.6 to 24.2) |
| Broker read_bytes (MiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |
| Broker write_bytes per msg | 1,577 (1,536 to 1,679) | 860 (819 to 881) | 799 (778 to 819) |
| cgroup block writes per msg | 1,582 (1,541 to 1,690) | 169 (138 to 179) | 125 (105 to 139) |
| Device flushes (whole disk) | 10 (9 to 11) | 1 (1 to 2) | 2 (1 to 3) |
| Bench client CPU (s) | 0.04 (0.02 to 0.06) | 0.02 (0.02 to 0.03) | 0.03 (0.03 to 0.03) |

### mixed-steady: publish+consume

3500 mixed messages, bodies averaging 413 B, 2 publisher(s) x 256 unconfirmed, 4 consumers

| Metric | arteria | arteria-interval | arteria-cluster |
| --- | ---: | ---: | ---: |
| Published msg/s | 500 (500 to 500) | 500 (500 to 500) | 500 (500 to 500) |
| Confirm latency p50 (ms) | 1.05 (1.05 to 3.89) | 0.04 (0.04 to 0.04) | 0.06 (0.05 to 0.06) |
| Confirm latency p99 (ms) | 2.18 (1.50 to 16.52) | 0.11 (0.11 to 0.11) | 0.16 (0.15 to 0.16) |
| Confirm latency p99.9 (ms) | 5.89 (4.90 to 74.72) | 0.18 (0.15 to 0.25) | 31.95 (12.57 to 39.39) |
| Consumed msg/s | 500 (500 to 500) | 500 (500 to 500) | 500 (500 to 500) |
| Wall time (s) | 7.00 (7.00 to 7.00) | 7.00 (7.00 to 7.00) | 7.00 (7.00 to 7.00) |
| Broker CPU (s) | 0.32 (0.32 to 0.34) | 0.18 (0.16 to 0.18) | 0.28 (0.27 to 0.28) |
| Broker CPU, average cores | 0.05 (0.05 to 0.05) | 0.03 (0.02 to 0.03) | 0.04 (0.04 to 0.04) |
| Broker CPU-s per 100k msgs | 9.14 (9.14 to 9.71) | 5.14 (4.57 to 5.14) | 8.00 (7.71 to 8.00) |
| RSS before (MiB) | 8.5 (8.5 to 8.6) | 8.3 (8.2 to 8.3) | 23.6 (23.4 to 24.0) |
| RSS peak (MiB) | 9.5 (9.4 to 9.6) | 9.3 (9.2 to 9.3) | 24.8 (24.6 to 25.1) |
| RSS at end (MiB) | 9.5 (9.4 to 9.6) | 9.3 (9.2 to 9.3) | 24.8 (24.6 to 25.1) |
| RSS after the settle pause (MiB) | 9.5 (9.4 to 9.6) | 9.3 (9.2 to 9.3) | 24.8 (24.6 to 25.1) |
| Broker read_bytes (MiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |
| Broker write_bytes per msg | 78,012 (49,797 to 79,316) | 4,035 (2,977 to 4,179) | 2,919 (2,214 to 3,061) |
| cgroup block writes per msg | 82,127 (52,500 to 83,439) | 4,144 (3,086 to 4,304) | 3,243 (2,538 to 3,478) |
| Device flushes (whole disk) | 3,540 (2,334 to 3,547) | 122 (118 to 130) | 647 (638 to 652) |
| Bench client CPU (s) | 0.87 (0.80 to 1.18) | 1.04 (0.99 to 1.08) | 1.09 (1.01 to 1.10) |

### mixed-burst: publish+consume

10000 mixed messages, bodies averaging 398 B, 2 publisher(s) x 256 unconfirmed, 4 consumers

| Metric | arteria | arteria-interval | arteria-cluster |
| --- | ---: | ---: | ---: |
| Published msg/s | 90,029 (76,447 to 90,435) | 382,953 (253,246 to 410,200) | 446,886 (441,203 to 466,485) |
| Confirm latency p50 (ms) | 2.86 (2.39 to 3.09) | 0.56 (0.53 to 0.60) | 0.43 (0.41 to 0.46) |
| Confirm latency p99 (ms) | 4.38 (3.94 to 12.76) | 1.08 (1.06 to 6.44) | 1.52 (1.24 to 1.64) |
| Confirm latency p99.9 (ms) | 4.41 (3.97 to 12.79) | 1.59 (1.21 to 6.74) | 1.56 (1.40 to 1.78) |
| Consumed msg/s | 90,039 (76,450 to 90,445) | 340,423 (253,234 to 409,629) | 446,778 (441,525 to 465,478) |
| Wall time (s) | 0.11 (0.11 to 0.13) | 0.03 (0.03 to 0.04) | 0.02 (0.02 to 0.02) |
| Broker CPU (s) | 0.05 (0.05 to 0.06) | 0.02 (0.02 to 0.03) | 0.06 (0.04 to 0.07) |
| Broker CPU, average cores | 0.45 (0.38 to 0.54) | 0.80 (0.50 to 1.00) | 2.61 (1.82 to 2.92) |
| Broker CPU-s per 100k msgs | 0.50 (0.50 to 0.60) | 0.20 (0.20 to 0.30) | 0.60 (0.40 to 0.70) |
| RSS before (MiB) | 9.5 (9.4 to 9.6) | 9.3 (9.2 to 9.3) | 24.8 (24.6 to 25.1) |
| RSS peak (MiB) | 11.3 (11.3 to 11.6) | 11.2 (10.8 to 11.3) | 27.1 (26.9 to 27.4) |
| RSS at end (MiB) | 11.3 (11.3 to 11.6) | 11.2 (10.8 to 11.3) | 27.1 (26.9 to 27.4) |
| RSS after the settle pause (MiB) | 11.3 (11.3 to 11.6) | 11.2 (10.8 to 11.3) | 27.1 (26.9 to 27.4) |
| Broker read_bytes (MiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |
| Broker write_bytes per msg | 1,615 (1,191 to 1,630) | 706 (700 to 711) | 701 (701 to 705) |
| cgroup block writes per msg | 1,622 (1,197 to 1,649) | 11 (5 to 18) | 7 (5 to 9) |
| Device flushes (whole disk) | 109 (100 to 109) | 1 (1 to 2) | 3 (3 to 3) |
| Bench client CPU (s) | 0.25 (0.25 to 0.30) | 0.26 (0.19 to 0.32) | 0.31 (0.30 to 0.31) |

### mixed-backlog: publish+consume

10000 mixed messages, bodies averaging 398 B, 2 publisher(s) x 256 unconfirmed, 2 consumers

| Metric | arteria | arteria-interval | arteria-cluster |
| --- | ---: | ---: | ---: |
| Published msg/s | 93,827 (91,379 to 95,265) | 503,250 (476,516 to 531,474) | 492,788 (468,043 to 538,233) |
| Confirm latency p50 (ms) | 2.45 (2.17 to 2.95) | 0.42 (0.40 to 0.43) | 0.40 (0.38 to 0.43) |
| Confirm latency p99 (ms) | 4.16 (3.28 to 12.58) | 1.18 (0.91 to 1.37) | 1.14 (0.88 to 1.20) |
| Confirm latency p99.9 (ms) | 4.21 (3.31 to 12.60) | 1.23 (1.03 to 1.40) | 1.30 (0.93 to 1.32) |
| Consumed msg/s | 93,829 (91,369 to 95,268) | 502,820 (476,703 to 530,739) | 492,855 (466,319 to 541,218) |
| Wall time (s) | 0.11 (0.11 to 0.11) | 0.02 (0.02 to 0.02) | 0.02 (0.02 to 0.02) |
| Broker CPU (s) | 0.03 (0.03 to 0.04) | 0.02 (0.02 to 0.02) | 0.04 (0.04 to 0.05) |
| Broker CPU, average cores | 0.28 (0.27 to 0.38) | 0.95 (0.95 to 1.00) | 2.11 (2.00 to 2.27) |
| Broker CPU-s per 100k msgs | 0.30 (0.30 to 0.40) | 0.20 (0.20 to 0.20) | 0.40 (0.40 to 0.50) |
| RSS before (MiB) | 11.3 (11.3 to 11.6) | 10.9 (10.9 to 11.3) | 27.1 (26.8 to 27.4) |
| RSS peak (MiB) | 12.7 (12.6 to 12.8) | 12.1 (11.7 to 12.5) | 28.5 (28.1 to 28.6) |
| RSS at end (MiB) | 12.7 (12.6 to 12.8) | 12.1 (11.7 to 12.5) | 28.5 (28.1 to 28.6) |
| RSS after the settle pause (MiB) | 12.7 (12.6 to 12.8) | 12.1 (11.7 to 12.5) | 28.5 (28.1 to 28.6) |
| Broker read_bytes (MiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |
| Broker write_bytes per msg | 1,565 (1,501 to 1,674) | 685 (685 to 688) | 682 (682 to 686) |
| cgroup block writes per msg | 1,583 (1,543 to 1,695) | 10 (9 to 13) | 8 (6 to 11) |
| Device flushes (whole disk) | 97 (89 to 104) | 1 (1 to 1) | 3 (3 to 3) |
| Bench client CPU (s) | 0.19 (0.17 to 0.22) | 0.20 (0.19 to 0.20) | 0.22 (0.21 to 0.23) |

### mixed-backlog: drain

5000 mixed messages, bodies averaging 398 B, 4 consumers draining the backlog

| Metric | arteria | arteria-interval | arteria-cluster |
| --- | ---: | ---: | ---: |
| Consumed msg/s | 531,279 (509,971 to 610,810) | 548,840 (473,932 to 625,472) | 519,783 (505,322 to 618,392) |
| Wall time (s) | 0.01 (0.01 to 0.01) | 0.01 (0.01 to 0.01) | 0.01 (0.01 to 0.01) |
| Broker CPU (s) | 0.01 (0.01 to 0.01) | 0.01 (0.01 to 0.01) | 0.03 (0.03 to 0.03) |
| Broker CPU, average cores | 1.00 (0.83 to 1.25) | 1.00 (0.91 to 1.25) | 2.73 (2.73 to 3.33) |
| Broker CPU-s per 100k msgs | 0.20 (0.20 to 0.20) | 0.20 (0.20 to 0.20) | 0.60 (0.60 to 0.60) |
| RSS before (MiB) | 12.7 (12.6 to 12.8) | 12.1 (11.7 to 12.5) | 28.5 (28.1 to 28.6) |
| RSS peak (MiB) | 14.2 (14.1 to 14.3) | 13.9 (13.9 to 14.1) | 30.6 (30.3 to 30.7) |
| RSS at end (MiB) | 14.2 (14.1 to 14.3) | 13.9 (13.9 to 14.1) | 30.6 (30.3 to 30.7) |
| RSS after the settle pause (MiB) | 14.2 (14.1 to 14.3) | 13.9 (13.9 to 14.1) | 30.6 (30.3 to 30.7) |
| Broker read_bytes (MiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |
| Broker write_bytes per msg | 36 (36 to 38) | 39 (38 to 39) | 37 (37 to 39) |
| cgroup block writes per msg | 0 (0 to 0) | 0 (0 to 0) | 0 (0 to 0) |
| Device flushes (whole disk) | 0 (0 to 0) | 0 (0 to 0) | 0 (0 to 0) |
| Bench client CPU (s) | 0.11 (0.09 to 0.12) | 0.10 (0.09 to 0.11) | 0.11 (0.10 to 0.11) |

### idle-after: idle 2 s

| Metric | arteria | arteria-interval | arteria-cluster |
| --- | ---: | ---: | ---: |
| Broker CPU, average cores | 0.0000 (0.0000 to 0.0050) | 0.0000 (0.0000 to 0.0000) | 0.0000 (0.0000 to 0.0000) |
| RSS (MiB) | 14.2 (14.1 to 14.3) | 13.9 (13.2 to 14.1) | 30.5 (29.9 to 30.6) |
| Threads | 5 (5 to 7) | 8 (8 to 9) | 14 (14 to 14) |
| Broker write_bytes (KiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |

### idle-restarted: idle 2 s

| Metric | arteria | arteria-interval | arteria-cluster |
| --- | ---: | ---: | ---: |
| Broker CPU, average cores | 0.0000 (0.0000 to 0.0050) | 0.0000 (0.0000 to 0.0000) | 0.0000 (0.0000 to 0.0000) |
| RSS (MiB) | 11.2 (11.1 to 11.5) | 11.3 (11.2 to 11.3) | 29.0 (28.8 to 29.0) |
| Threads | 3 (3 to 3) | 3 (3 to 3) | 9 (9 to 9) |
| Broker write_bytes (KiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |

