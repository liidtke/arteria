Each cell is the median of 3 runs, with the range in parentheses.

Broker limits: per broker/node cgroup: CPU 6 CPUs, memory 2048 MiB.

Cluster node data: a: /home/aldo/.cache/arteria-bench/data (/dev/nvme0n1p2[/@/home] btrfs); b: /media/Backup/podman-volume (/dev/sdb1 xfs); c: /media/Storage/arteria-bench (/dev/sdc1 ext4).

### Footprint

| Metric | arteria | arteria-interval | arteria-cluster |
| --- | ---: | ---: | ---: |
| Binary or image size (MB) | 4.5 (4.5 to 4.5) | 4.5 (4.5 to 4.5) | 4.5 (4.5 to 4.5) |
| Start to first accepted connection, empty data (ms) | 9 (7 to 20) | 9 (9 to 26) | 196 (184 to 208) |
| Broker-reported start time (ms) | n/a | n/a | n/a |
| Start on the data left by the runs (ms) | 31 (26 to 32) | 28 (22 to 32) | 159 (145 to 166) |
| Stop after the runs, SIGTERM to exit (ms) | 37 (29 to 39) | 39 (4 to 46) | 39 (1 to 44) |
| Data on disk after the runs, apparent (MiB) | 16.2 (16.2 to 16.2) | 16.2 (16.2 to 16.2) | 16.2 (16.2 to 16.2) |
| Data on disk after the runs, allocated (MiB) | 16.3 (16.3 to 16.3) | 16.3 (16.3 to 16.3) | 19.9 (18.2 to 19.9) |

Arteria binary started directly (no systemd-run), empty data dir, 5 times: median 4.5 ms, min 2.4, max 5.2; RSS at that moment 5.5 MiB.

### idle-start: idle 2 s

| Metric | arteria | arteria-interval | arteria-cluster |
| --- | ---: | ---: | ---: |
| Broker CPU, average cores | 0.0000 (0.0000 to 0.0000) | 0.0000 (0.0000 to 0.0000) | 0.0000 (0.0000 to 0.0000) |
| RSS (MiB) | 7.7 (7.6 to 7.8) | 7.5 (7.5 to 7.6) | 23.3 (23.2 to 23.3) |
| Threads | 4 (4 to 4) | 4 (4 to 4) | 12 (12 to 12) |
| Broker write_bytes (KiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |

### mixed-warmup: publish+consume

800 mixed messages, bodies averaging 397 B, 2 publisher(s) x 256 unconfirmed, 4 consumers

| Metric | arteria | arteria-interval | arteria-cluster |
| --- | ---: | ---: | ---: |
| Published msg/s | 64,569 (41,267 to 68,144) | 273,675 (267,587 to 322,542) | 277,735 (266,838 to 322,345) |
| Confirm latency p50 (ms) | 2.95 (2.41 to 3.15) | 0.56 (0.45 to 0.60) | 0.67 (0.52 to 0.67) |
| Confirm latency p99 (ms) | 4.42 (4.27 to 4.48) | 0.97 (0.71 to 1.09) | 1.07 (1.06 to 1.14) |
| Confirm latency p99.9 (ms) | 4.49 (4.45 to 6.72) | 0.98 (0.71 to 1.09) | 1.07 (1.07 to 1.14) |
| Consumed msg/s | 64,436 (41,108 to 68,094) | 275,106 (266,369 to 322,874) | 275,853 (264,455 to 320,067) |
| Wall time (s) | 0.01 (0.01 to 0.02) | 0.00 (0.00 to 0.00) | 0.00 (0.00 to 0.00) |
| Broker CPU (s) | 0.01 (0.00 to 0.01) | 0.00 (0.00 to 0.00) | 0.01 (0.00 to 0.02) |
| Broker CPU, average cores | 0.45 (0.00 to 0.77) | 0.00 (0.00 to 0.00) | 3.33 (0.00 to 6.67) |
| Broker CPU-s per 100k msgs | 1.25 (0.00 to 1.25) | 0.00 (0.00 to 0.00) | 1.25 (0.00 to 2.50) |
| RSS before (MiB) | 8.0 (8.0 to 8.1) | 7.9 (7.9 to 8.0) | 24.0 (24.0 to 24.1) |
| RSS peak (MiB) | 9.7 (9.5 to 9.8) | 9.3 (9.2 to 9.4) | 26.5 (26.2 to 26.7) |
| RSS at end (MiB) | 9.7 (9.5 to 9.8) | 9.3 (9.2 to 9.4) | 26.5 (26.2 to 26.7) |
| RSS after the settle pause (MiB) | 9.7 (9.5 to 9.8) | 9.5 (9.4 to 9.6) | 26.6 (26.5 to 26.9) |
| Broker read_bytes (MiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |
| Broker write_bytes per msg | 1,587 (1,439 to 1,603) | 829 (824 to 891) | 819 (809 to 850) |
| cgroup block writes per msg | 1,587 (1,428 to 1,603) | 128 (108 to 184) | 93 (93 to 127) |
| Device flushes (whole disk) | 9 (7 to 9) | 1 (1 to 2) | 3 (2 to 4) |
| Bench client CPU (s) | 0.02 (0.02 to 0.07) | 0.01 (0.01 to 0.02) | 0.02 (0.02 to 0.02) |

### mixed-steady: publish+consume

3500 mixed messages, bodies averaging 413 B, 2 publisher(s) x 256 unconfirmed, 4 consumers

| Metric | arteria | arteria-interval | arteria-cluster |
| --- | ---: | ---: | ---: |
| Published msg/s | 500 (500 to 500) | 500 (500 to 500) | 500 (480 to 500) |
| Confirm latency p50 (ms) | 1.07 (1.07 to 1.07) | 0.04 (0.04 to 0.04) | 0.08 (0.07 to 0.08) |
| Confirm latency p99 (ms) | 1.69 (1.55 to 2.75) | 0.12 (0.11 to 0.12) | 325.87 (275.81 to 331.94) |
| Confirm latency p99.9 (ms) | 9.64 (4.87 to 16.97) | 0.16 (0.15 to 0.17) | 389.55 (347.46 to 417.68) |
| Consumed msg/s | 500 (500 to 500) | 500 (500 to 500) | 500 (480 to 500) |
| Wall time (s) | 7.00 (7.00 to 7.00) | 7.00 (7.00 to 7.00) | 7.00 (7.00 to 7.29) |
| Broker CPU (s) | 0.41 (0.41 to 0.41) | 0.34 (0.33 to 0.36) | 0.39 (0.37 to 0.39) |
| Broker CPU, average cores | 0.06 (0.06 to 0.06) | 0.05 (0.05 to 0.05) | 0.05 (0.05 to 0.06) |
| Broker CPU-s per 100k msgs | 11.71 (11.71 to 11.71) | 9.71 (9.43 to 10.29) | 11.14 (10.57 to 11.14) |
| RSS before (MiB) | 9.5 (9.5 to 9.5) | 9.5 (9.4 to 9.6) | 26.6 (26.5 to 26.6) |
| RSS peak (MiB) | 11.4 (11.4 to 11.4) | 11.8 (11.8 to 12.0) | 29.1 (29.0 to 29.2) |
| RSS at end (MiB) | 11.4 (11.4 to 11.4) | 11.8 (11.8 to 12.0) | 29.1 (29.0 to 29.2) |
| RSS after the settle pause (MiB) | 11.4 (11.4 to 11.4) | 11.8 (11.8 to 12.0) | 29.1 (29.0 to 29.2) |
| Broker read_bytes (MiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |
| Broker write_bytes per msg | 71,104 (70,849 to 72,452) | 6,709 (6,654 to 7,399) | 5,053 (4,211 to 5,119) |
| cgroup block writes per msg | 75,123 (74,825 to 76,457) | 6,646 (6,631 to 7,385) | 5,611 (4,622 to 5,682) |
| Device flushes (whole disk) | 3,522 (3,514 to 3,524) | 127 (116 to 132) | 731 (729 to 765) |
| Bench client CPU (s) | 1.27 (1.23 to 1.60) | 1.30 (1.16 to 1.37) | 1.32 (1.29 to 1.34) |

### mixed-burst: publish+consume

10000 mixed messages, bodies averaging 398 B, 2 publisher(s) x 256 unconfirmed, 4 consumers

| Metric | arteria | arteria-interval | arteria-cluster |
| --- | ---: | ---: | ---: |
| Published msg/s | 104,847 (55,833 to 104,879) | 459,278 (432,110 to 474,277) | 421,088 (397,862 to 435,889) |
| Confirm latency p50 (ms) | 2.27 (2.21 to 2.31) | 0.42 (0.41 to 0.43) | 0.47 (0.46 to 0.51) |
| Confirm latency p99 (ms) | 3.64 (3.43 to 84.04) | 1.39 (1.03 to 2.11) | 1.66 (1.52 to 2.77) |
| Confirm latency p99.9 (ms) | 3.70 (3.64 to 84.07) | 1.55 (1.20 to 2.22) | 2.01 (1.64 to 2.86) |
| Consumed msg/s | 104,832 (55,829 to 104,872) | 459,436 (431,858 to 472,832) | 419,758 (395,463 to 436,376) |
| Wall time (s) | 0.10 (0.10 to 0.18) | 0.02 (0.02 to 0.02) | 0.02 (0.02 to 0.03) |
| Broker CPU (s) | 0.04 (0.04 to 0.04) | 0.02 (0.02 to 0.02) | 0.06 (0.06 to 0.07) |
| Broker CPU, average cores | 0.42 (0.22 to 0.42) | 0.91 (0.87 to 0.91) | 2.50 (2.31 to 2.92) |
| Broker CPU-s per 100k msgs | 0.40 (0.40 to 0.40) | 0.20 (0.20 to 0.20) | 0.60 (0.60 to 0.70) |
| RSS before (MiB) | 11.4 (11.4 to 11.4) | 11.8 (11.8 to 12.0) | 29.1 (29.0 to 29.2) |
| RSS peak (MiB) | 13.5 (13.4 to 13.8) | 14.7 (14.4 to 14.8) | 31.5 (31.3 to 31.6) |
| RSS at end (MiB) | 13.5 (13.4 to 13.8) | 14.7 (14.4 to 14.8) | 31.5 (31.3 to 31.6) |
| RSS after the settle pause (MiB) | 13.5 (13.4 to 13.8) | 14.7 (14.4 to 14.8) | 31.5 (31.3 to 31.6) |
| Broker read_bytes (MiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |
| Broker write_bytes per msg | 1,470 (1,343 to 1,547) | 710 (707 to 711) | 710 (709 to 713) |
| cgroup block writes per msg | 1,466 (1,339 to 1,570) | 12 (9 to 14) | 11 (8 to 13) |
| Device flushes (whole disk) | 82 (82 to 84) | 1 (1 to 1) | 7 (5 to 7) |
| Bench client CPU (s) | 0.21 (0.21 to 0.25) | 0.18 (0.16 to 0.19) | 0.23 (0.22 to 0.25) |

### mixed-backlog: publish+consume

10000 mixed messages, bodies averaging 398 B, 2 publisher(s) x 256 unconfirmed, 2 consumers

| Metric | arteria | arteria-interval | arteria-cluster |
| --- | ---: | ---: | ---: |
| Published msg/s | 106,721 (103,811 to 112,496) | 545,609 (517,301 to 565,941) | 487,157 (484,037 to 492,541) |
| Confirm latency p50 (ms) | 2.13 (2.11 to 2.14) | 0.32 (0.31 to 0.34) | 0.40 (0.38 to 0.42) |
| Confirm latency p99 (ms) | 3.40 (3.09 to 5.52) | 1.36 (1.31 to 1.54) | 1.40 (1.15 to 2.17) |
| Confirm latency p99.9 (ms) | 3.45 (3.14 to 7.73) | 1.83 (1.57 to 2.03) | 1.47 (1.18 to 2.18) |
| Consumed msg/s | 106,704 (103,787 to 112,497) | 545,397 (517,654 to 566,324) | 486,922 (468,687 to 495,102) |
| Wall time (s) | 0.09 (0.09 to 0.10) | 0.02 (0.02 to 0.02) | 0.02 (0.02 to 0.02) |
| Broker CPU (s) | 0.03 (0.03 to 0.04) | 0.02 (0.01 to 0.02) | 0.04 (0.04 to 0.05) |
| Broker CPU, average cores | 0.33 (0.31 to 0.43) | 1.00 (0.53 to 1.11) | 1.90 (1.82 to 2.38) |
| Broker CPU-s per 100k msgs | 0.30 (0.30 to 0.40) | 0.20 (0.10 to 0.20) | 0.40 (0.40 to 0.50) |
| RSS before (MiB) | 13.5 (13.4 to 13.5) | 14.4 (14.4 to 14.6) | 31.3 (31.3 to 31.3) |
| RSS peak (MiB) | 14.6 (14.3 to 14.8) | 15.5 (15.3 to 15.8) | 33.9 (33.6 to 34.0) |
| RSS at end (MiB) | 14.6 (14.3 to 14.8) | 15.5 (15.3 to 15.8) | 33.9 (33.6 to 34.0) |
| RSS after the settle pause (MiB) | 14.6 (14.3 to 14.8) | 15.5 (15.3 to 15.9) | 33.9 (33.7 to 34.0) |
| Broker read_bytes (MiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |
| Broker write_bytes per msg | 1,559 (1,475 to 1,575) | 689 (684 to 691) | 693 (690 to 695) |
| cgroup block writes per msg | 1,575 (1,489 to 1,591) | 9 (5 to 10) | 12 (10 to 15) |
| Device flushes (whole disk) | 84 (81 to 85) | 1 (1 to 1) | 7 (6 to 7) |
| Bench client CPU (s) | 0.16 (0.13 to 0.17) | 0.15 (0.13 to 0.17) | 0.19 (0.13 to 0.19) |

### mixed-backlog: drain

5000 mixed messages, bodies averaging 398 B, 4 consumers draining the backlog

| Metric | arteria | arteria-interval | arteria-cluster |
| --- | ---: | ---: | ---: |
| Consumed msg/s | 547,515 (461,340 to 581,766) | 511,437 (511,103 to 537,784) | 501,225 (475,336 to 517,480) |
| Wall time (s) | 0.01 (0.01 to 0.01) | 0.01 (0.01 to 0.01) | 0.01 (0.01 to 0.01) |
| Broker CPU (s) | 0.01 (0.01 to 0.02) | 0.01 (0.00 to 0.01) | 0.02 (0.01 to 0.02) |
| Broker CPU, average cores | 1.11 (1.00 to 1.82) | 1.00 (0.00 to 1.11) | 1.82 (0.91 to 2.00) |
| Broker CPU-s per 100k msgs | 0.20 (0.20 to 0.40) | 0.20 (0.00 to 0.20) | 0.40 (0.20 to 0.40) |
| RSS before (MiB) | 14.6 (14.3 to 14.8) | 15.6 (15.4 to 15.9) | 34.0 (33.7 to 34.1) |
| RSS peak (MiB) | 16.3 (16.2 to 16.6) | 16.7 (16.7 to 17.5) | 36.4 (36.1 to 36.4) |
| RSS at end (MiB) | 16.3 (16.2 to 16.6) | 16.7 (16.7 to 17.5) | 36.4 (36.1 to 36.4) |
| RSS after the settle pause (MiB) | 16.3 (16.2 to 16.6) | 16.7 (16.7 to 17.5) | 36.4 (36.1 to 36.4) |
| Broker read_bytes (MiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |
| Broker write_bytes per msg | 33 (32 to 36) | 34 (34 to 35) | 39 (39 to 39) |
| cgroup block writes per msg | 0 (0 to 0) | 0 (0 to 0) | 0 (0 to 0) |
| Device flushes (whole disk) | 0 (0 to 0) | 0 (0 to 0) | 0 (0 to 0) |
| Bench client CPU (s) | 0.07 (0.07 to 0.08) | 0.05 (0.05 to 0.06) | 0.06 (0.06 to 0.06) |

### idle-after: idle 2 s

| Metric | arteria | arteria-interval | arteria-cluster |
| --- | ---: | ---: | ---: |
| Broker CPU, average cores | 0.0000 (0.0000 to 0.0000) | 0.0000 (0.0000 to 0.0000) | 0.0000 (0.0000 to 0.0000) |
| RSS (MiB) | 16.3 (16.2 to 16.6) | 15.6 (15.5 to 15.9) | 35.6 (35.6 to 35.8) |
| Threads | 7 (6 to 7) | 27 (26 to 28) | 41 (41 to 42) |
| Broker write_bytes (KiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |

### idle-restarted: idle 2 s

| Metric | arteria | arteria-interval | arteria-cluster |
| --- | ---: | ---: | ---: |
| Broker CPU, average cores | 0.0000 (0.0000 to 0.0000) | 0.0000 (0.0000 to 0.0000) | 0.0000 (0.0000 to 0.0000) |
| RSS (MiB) | 12.6 (12.6 to 12.6) | 12.6 (12.6 to 12.6) | 31.1 (31.1 to 31.3) |
| Threads | 4 (4 to 4) | 4 (4 to 4) | 12 (12 to 12) |
| Broker write_bytes (KiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |

