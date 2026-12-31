Each cell is the median of 3 runs, with the range in parentheses.

Broker limits: per broker/node cgroup: CPU 6 CPUs, memory 2048 MiB.

Cluster node data: a: /home/aldo/.cache/arteria-bench/data (/dev/nvme0n1p2[/@/home] btrfs); b: /media/Backup/podman-volume (/dev/sdb1 xfs); c: /media/Storage/arteria-bench (/dev/sdc1 ext4).

### Footprint

| Metric | arteria | arteria-interval | arteria-cluster |
| --- | ---: | ---: | ---: |
| Binary or image size (MB) | 3.3 (3.3 to 3.3) | 3.3 (3.3 to 3.3) | 3.3 (3.3 to 3.3) |
| Start to first accepted connection, empty data (ms) | 9 (9 to 15) | 9 (7 to 21) | 186 (176 to 357) |
| Broker-reported start time (ms) | n/a | n/a | n/a |
| Start on the data left by the runs (ms) | 33 (28 to 35) | 31 (22 to 33) | 169 (154 to 172) |
| Stop after the runs, SIGTERM to exit (ms) | 47 (45 to 51) | 42 (2 to 49) | 44 (6 to 46) |
| Data on disk after the runs, apparent (MiB) | 16.2 (16.2 to 16.2) | 16.2 (16.2 to 16.2) | 16.2 (16.2 to 16.2) |
| Data on disk after the runs, allocated (MiB) | 16.3 (16.3 to 16.3) | 16.3 (16.3 to 16.3) | 18.5 (18.0 to 22.4) |

Arteria binary started directly (no systemd-run), empty data dir, 5 times: median 4.5 ms, min 2.6, max 8.4; RSS at that moment 4.9 MiB.

### idle-start: idle 2 s

| Metric | arteria | arteria-interval | arteria-cluster |
| --- | ---: | ---: | ---: |
| Broker CPU, average cores | 0.0000 (0.0000 to 0.0000) | 0.0000 (0.0000 to 0.0000) | 0.0000 (0.0000 to 0.0000) |
| RSS (MiB) | 6.9 (6.9 to 7.0) | 6.9 (6.9 to 7.1) | 20.9 (20.8 to 21.1) |
| Threads | 3 (3 to 3) | 3 (3 to 3) | 9 (9 to 9) |
| Broker write_bytes (KiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |

### mixed-warmup: publish+consume

800 mixed messages, bodies averaging 397 B, 2 publisher(s) x 256 unconfirmed, 4 consumers

| Metric | arteria | arteria-interval | arteria-cluster |
| --- | ---: | ---: | ---: |
| Published msg/s | 39,613 (32,362 to 53,784) | 213,326 (205,680 to 255,422) | 206,575 (120,625 to 280,437) |
| Confirm latency p50 (ms) | 3.76 (3.67 to 4.80) | 0.97 (0.76 to 0.97) | 0.94 (0.68 to 1.14) |
| Confirm latency p99 (ms) | 6.59 (4.04 to 6.87) | 1.34 (1.03 to 1.49) | 1.57 (1.27 to 3.97) |
| Confirm latency p99.9 (ms) | 6.61 (4.05 to 6.87) | 1.34 (1.03 to 1.49) | 1.57 (1.29 to 3.97) |
| Consumed msg/s | 39,630 (32,375 to 53,832) | 212,717 (205,279 to 251,898) | 204,960 (119,919 to 276,617) |
| Wall time (s) | 0.02 (0.01 to 0.03) | 0.00 (0.00 to 0.00) | 0.00 (0.00 to 0.01) |
| Broker CPU (s) | 0.01 (0.00 to 0.02) | 0.00 (0.00 to 0.01) | 0.01 (0.00 to 0.02) |
| Broker CPU, average cores | 0.50 (0.00 to 0.74) | 0.00 (0.00 to 2.50) | 2.50 (0.00 to 2.50) |
| Broker CPU-s per 100k msgs | 1.25 (0.00 to 2.50) | 0.00 (0.00 to 1.25) | 1.25 (0.00 to 2.50) |
| RSS before (MiB) | 7.2 (7.2 to 7.2) | 7.2 (7.2 to 7.2) | 21.6 (21.4 to 21.8) |
| RSS peak (MiB) | 9.2 (9.1 to 9.3) | 8.9 (8.8 to 8.9) | 24.0 (23.9 to 24.0) |
| RSS at end (MiB) | 9.2 (9.1 to 9.3) | 8.9 (8.8 to 8.9) | 24.0 (23.9 to 24.0) |
| RSS after the settle pause (MiB) | 9.2 (9.1 to 9.3) | 8.9 (8.8 to 8.9) | 24.1 (24.1 to 24.2) |
| Broker read_bytes (MiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |
| Broker write_bytes per msg | 2,196 (2,186 to 3,139) | 1,009 (998 to 1,183) | 876 (865 to 922) |
| cgroup block writes per msg | 2,212 (2,196 to 3,174) | 358 (169 to 676) | 175 (128 to 223) |
| Device flushes (whole disk) | 14 (12 to 17) | 3 (2 to 3) | 5 (3 to 6) |
| Bench client CPU (s) | 0.02 (0.02 to 0.06) | 0.02 (0.02 to 0.02) | 0.03 (0.03 to 0.04) |

### mixed-steady: publish+consume

3500 mixed messages, bodies averaging 413 B, 2 publisher(s) x 256 unconfirmed, 4 consumers

| Metric | arteria | arteria-interval | arteria-cluster |
| --- | ---: | ---: | ---: |
| Published msg/s | 500 (500 to 500) | 500 (500 to 500) | 500 (498 to 500) |
| Confirm latency p50 (ms) | 1.07 (1.06 to 1.08) | 0.05 (0.04 to 0.05) | 0.08 (0.06 to 0.08) |
| Confirm latency p99 (ms) | 1.57 (1.48 to 1.90) | 0.14 (0.14 to 0.15) | 125.89 (91.19 to 138.02) |
| Confirm latency p99.9 (ms) | 4.85 (3.87 to 5.75) | 0.34 (0.29 to 0.36) | 212.43 (171.63 to 232.09) |
| Consumed msg/s | 500 (500 to 500) | 500 (500 to 500) | 500 (498 to 500) |
| Wall time (s) | 7.00 (7.00 to 7.00) | 7.00 (7.00 to 7.00) | 7.00 (7.00 to 7.03) |
| Broker CPU (s) | 0.40 (0.38 to 0.43) | 0.28 (0.25 to 0.29) | 0.41 (0.36 to 0.42) |
| Broker CPU, average cores | 0.06 (0.05 to 0.06) | 0.04 (0.04 to 0.04) | 0.06 (0.05 to 0.06) |
| Broker CPU-s per 100k msgs | 11.43 (10.86 to 12.29) | 8.00 (7.14 to 8.29) | 11.71 (10.29 to 12.00) |
| RSS before (MiB) | 9.1 (9.1 to 9.3) | 8.9 (8.8 to 8.9) | 24.1 (24.1 to 24.2) |
| RSS peak (MiB) | 10.8 (10.7 to 11.0) | 10.6 (10.5 to 10.7) | 26.2 (26.1 to 26.3) |
| RSS at end (MiB) | 10.8 (10.7 to 11.0) | 10.6 (10.5 to 10.7) | 26.2 (26.1 to 26.3) |
| RSS after the settle pause (MiB) | 10.8 (10.7 to 11.0) | 10.6 (10.5 to 10.7) | 26.2 (26.1 to 26.3) |
| Broker read_bytes (MiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |
| Broker write_bytes per msg | 74,313 (73,234 to 74,492) | 12,681 (12,345 to 14,500) | 4,770 (4,604 to 5,348) |
| cgroup block writes per msg | 78,364 (77,261 to 78,648) | 13,005 (12,627 to 14,818) | 5,353 (5,137 to 5,986) |
| Device flushes (whole disk) | 3,544 (3,541 to 3,575) | 399 (389 to 404) | 916 (902 to 975) |
| Bench client CPU (s) | 0.99 (0.90 to 1.33) | 1.08 (1.00 to 1.14) | 1.12 (1.12 to 1.12) |

### mixed-burst: publish+consume

10000 mixed messages, bodies averaging 398 B, 2 publisher(s) x 256 unconfirmed, 4 consumers

| Metric | arteria | arteria-interval | arteria-cluster |
| --- | ---: | ---: | ---: |
| Published msg/s | 48,731 (46,040 to 52,860) | 315,995 (301,127 to 350,804) | 440,420 (435,840 to 454,353) |
| Confirm latency p50 (ms) | 5.09 (4.80 to 5.11) | 0.70 (0.61 to 0.71) | 0.44 (0.43 to 0.46) |
| Confirm latency p99 (ms) | 7.61 (7.09 to 11.04) | 1.37 (1.36 to 2.55) | 1.65 (1.53 to 2.50) |
| Confirm latency p99.9 (ms) | 11.09 (7.14 to 12.07) | 1.72 (1.58 to 3.33) | 1.77 (1.55 to 2.57) |
| Consumed msg/s | 48,723 (46,037 to 52,853) | 316,004 (300,891 to 349,946) | 439,862 (435,379 to 454,224) |
| Wall time (s) | 0.20 (0.19 to 0.22) | 0.03 (0.03 to 0.03) | 0.02 (0.02 to 0.02) |
| Broker CPU (s) | 0.12 (0.12 to 0.13) | 0.03 (0.03 to 0.04) | 0.05 (0.05 to 0.07) |
| Broker CPU, average cores | 0.60 (0.59 to 0.63) | 0.94 (0.91 to 1.38) | 2.17 (2.08 to 2.92) |
| Broker CPU-s per 100k msgs | 1.20 (1.20 to 1.30) | 0.30 (0.30 to 0.40) | 0.50 (0.50 to 0.70) |
| RSS before (MiB) | 10.8 (10.7 to 11.0) | 10.6 (10.5 to 10.7) | 26.2 (26.1 to 26.3) |
| RSS peak (MiB) | 13.1 (12.9 to 13.1) | 12.6 (12.6 to 12.6) | 28.1 (27.8 to 28.2) |
| RSS at end (MiB) | 13.1 (12.9 to 13.1) | 12.6 (12.6 to 12.6) | 28.1 (27.8 to 28.2) |
| RSS after the settle pause (MiB) | 13.1 (12.9 to 13.1) | 12.6 (12.6 to 12.6) | 28.1 (27.8 to 28.2) |
| Broker read_bytes (MiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |
| Broker write_bytes per msg | 3,860 (3,492 to 4,334) | 725 (722 to 729) | 715 (712 to 719) |
| cgroup block writes per msg | 3,908 (3,537 to 4,399) | 39 (23 to 40) | 15 (13 to 20) |
| Device flushes (whole disk) | 158 (154 to 168) | 2 (2 to 2) | 7 (7 to 8) |
| Bench client CPU (s) | 0.32 (0.27 to 0.35) | 0.27 (0.27 to 0.30) | 0.31 (0.26 to 0.32) |

### mixed-backlog: publish+consume

10000 mixed messages, bodies averaging 398 B, 2 publisher(s) x 256 unconfirmed, 2 consumers

| Metric | arteria | arteria-interval | arteria-cluster |
| --- | ---: | ---: | ---: |
| Published msg/s | 48,217 (46,818 to 48,582) | 400,448 (281,698 to 420,321) | 542,360 (420,288 to 612,179) |
| Confirm latency p50 (ms) | 5.16 (5.04 to 5.29) | 0.51 (0.50 to 0.53) | 0.36 (0.33 to 0.47) |
| Confirm latency p99 (ms) | 9.84 (6.21 to 10.02) | 1.43 (1.23 to 11.04) | 1.49 (1.19 to 2.08) |
| Confirm latency p99.9 (ms) | 9.89 (6.27 to 12.98) | 1.48 (1.30 to 11.09) | 1.53 (1.37 to 2.11) |
| Consumed msg/s | 48,215 (46,815 to 48,585) | 400,168 (281,783 to 420,311) | 545,602 (420,237 to 611,015) |
| Wall time (s) | 0.21 (0.21 to 0.21) | 0.03 (0.02 to 0.04) | 0.02 (0.02 to 0.02) |
| Broker CPU (s) | 0.12 (0.12 to 0.13) | 0.02 (0.02 to 0.03) | 0.05 (0.04 to 0.05) |
| Broker CPU, average cores | 0.58 (0.58 to 0.61) | 0.83 (0.56 to 1.20) | 2.35 (2.08 to 2.63) |
| Broker CPU-s per 100k msgs | 1.20 (1.20 to 1.30) | 0.20 (0.20 to 0.30) | 0.50 (0.40 to 0.50) |
| RSS before (MiB) | 12.9 (12.8 to 12.9) | 12.6 (12.4 to 12.6) | 27.8 (27.8 to 28.2) |
| RSS peak (MiB) | 13.8 (13.7 to 14.2) | 13.4 (13.2 to 13.7) | 30.2 (30.0 to 30.4) |
| RSS at end (MiB) | 13.8 (13.7 to 14.2) | 13.4 (13.2 to 13.7) | 30.2 (30.0 to 30.4) |
| RSS after the settle pause (MiB) | 13.8 (13.7 to 14.2) | 13.4 (13.2 to 13.7) | 30.2 (30.0 to 30.4) |
| Broker read_bytes (MiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |
| Broker write_bytes per msg | 4,355 (4,211 to 5,168) | 707 (706 to 717) | 693 (691 to 694) |
| cgroup block writes per msg | 4,412 (4,268 to 5,231) | 45 (38 to 47) | 14 (14 to 16) |
| Device flushes (whole disk) | 154 (152 to 157) | 2 (2 to 2) | 7 (5 to 7) |
| Bench client CPU (s) | 0.24 (0.20 to 0.25) | 0.22 (0.21 to 0.23) | 0.19 (0.17 to 0.21) |

### mixed-backlog: drain

5000 mixed messages, bodies averaging 398 B, 4 consumers draining the backlog

| Metric | arteria | arteria-interval | arteria-cluster |
| --- | ---: | ---: | ---: |
| Consumed msg/s | 589,978 (584,456 to 648,514) | 541,619 (454,331 to 640,317) | 525,755 (520,096 to 554,137) |
| Wall time (s) | 0.01 (0.01 to 0.01) | 0.01 (0.01 to 0.01) | 0.01 (0.01 to 0.01) |
| Broker CPU (s) | 0.01 (0.00 to 0.01) | 0.01 (0.01 to 0.01) | 0.03 (0.02 to 0.04) |
| Broker CPU, average cores | 1.00 (0.00 to 1.25) | 1.11 (0.91 to 1.25) | 3.00 (2.00 to 4.00) |
| Broker CPU-s per 100k msgs | 0.20 (0.00 to 0.20) | 0.20 (0.20 to 0.20) | 0.60 (0.40 to 0.80) |
| RSS before (MiB) | 13.8 (13.7 to 14.2) | 13.4 (13.2 to 13.7) | 30.2 (30.0 to 30.4) |
| RSS peak (MiB) | 15.8 (15.4 to 16.0) | 15.5 (15.4 to 15.7) | 30.6 (30.6 to 30.8) |
| RSS at end (MiB) | 15.8 (15.4 to 16.0) | 15.5 (15.4 to 15.7) | 30.6 (30.6 to 30.8) |
| RSS after the settle pause (MiB) | 15.8 (15.4 to 16.0) | 15.5 (15.4 to 15.7) | 30.6 (30.6 to 30.8) |
| Broker read_bytes (MiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |
| Broker write_bytes per msg | 36 (36 to 37) | 37 (35 to 38) | 39 (39 to 39) |
| cgroup block writes per msg | 0 (0 to 0) | 0 (0 to 0) | 0 (0 to 0) |
| Device flushes (whole disk) | 0 (0 to 0) | 0 (0 to 0) | 0 (0 to 0) |
| Bench client CPU (s) | 0.10 (0.10 to 0.11) | 0.10 (0.09 to 0.10) | 0.12 (0.10 to 0.12) |

### idle-after: idle 2 s

| Metric | arteria | arteria-interval | arteria-cluster |
| --- | ---: | ---: | ---: |
| Broker CPU, average cores | 0.0000 (0.0000 to 0.0000) | 0.0000 (0.0000 to 0.0000) | 0.0000 (0.0000 to 0.0000) |
| RSS (MiB) | 15.8 (15.1 to 16.1) | 14.6 (14.1 to 14.7) | 30.6 (30.4 to 30.6) |
| Threads | 9 (9 to 9) | 9 (9 to 9) | 27 (27 to 27) |
| Broker write_bytes (KiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |

### idle-restarted: idle 2 s

| Metric | arteria | arteria-interval | arteria-cluster |
| --- | ---: | ---: | ---: |
| Broker CPU, average cores | 0.0000 (0.0000 to 0.0000) | 0.0000 (0.0000 to 0.0000) | 0.0000 (0.0000 to 0.0000) |
| RSS (MiB) | 11.8 (11.7 to 11.9) | 11.7 (11.5 to 11.8) | 28.6 (28.3 to 28.7) |
| Threads | 3 (3 to 3) | 3 (3 to 3) | 9 (9 to 9) |
| Broker write_bytes (KiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |

