Each cell is the median of 3 runs, with the range in parentheses.

Broker limits: per broker/node cgroup: CPU 6 CPUs, memory 2048 MiB.

Cluster node data: a: /home/aldo/.cache/arteria-bench/data (/dev/nvme0n1p2[/@/home] btrfs); b: /media/Backup/podman-volume (/dev/sdb1 xfs); c: /media/Storage/arteria-bench (/dev/sdc1 ext4).

### Footprint

| Metric | arteria | arteria-interval | arteria-cluster |
| --- | ---: | ---: | ---: |
| Binary or image size (MB) | 4.5 (4.5 to 4.5) | 4.5 (4.5 to 4.5) | 4.5 (4.5 to 4.5) |
| Start to first accepted connection, empty data (ms) | 16 (9 to 25) | 9 (7 to 18) | 157 (154 to 193) |
| Broker-reported start time (ms) | n/a | n/a | n/a |
| Start on the data left by the runs (ms) | 30 (28 to 44) | 34 (32 to 36) | 159 (151 to 178) |
| Stop after the runs, SIGTERM to exit (ms) | 27 (5 to 51) | 42 (40 to 44) | 40 (7 to 44) |
| Data on disk after the runs, apparent (MiB) | 16.2 (16.2 to 16.2) | 16.2 (16.2 to 16.2) | 16.2 (16.2 to 16.2) |
| Data on disk after the runs, allocated (MiB) | 16.3 (16.3 to 16.3) | 16.3 (16.3 to 16.3) | 18.3 (18.0 to 18.4) |

Arteria binary started directly (no systemd-run), empty data dir, 5 times: median 4.9 ms, min 4.6, max 60.1; RSS at that moment 5.5 MiB.

### idle-start: idle 2 s

| Metric | arteria | arteria-interval | arteria-cluster |
| --- | ---: | ---: | ---: |
| Broker CPU, average cores | 0.0000 (0.0000 to 0.0000) | 0.0000 (0.0000 to 0.0000) | 0.0000 (0.0000 to 0.0000) |
| RSS (MiB) | 7.5 (7.5 to 7.8) | 7.7 (7.5 to 7.7) | 23.4 (23.0 to 23.6) |
| Threads | 4 (4 to 4) | 4 (4 to 4) | 12 (12 to 12) |
| Broker write_bytes (KiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |

### mixed-warmup: publish+consume

800 mixed messages, bodies averaging 397 B, 2 publisher(s) x 256 unconfirmed, 4 consumers

| Metric | arteria | arteria-interval | arteria-cluster |
| --- | ---: | ---: | ---: |
| Published msg/s | 60,342 (40,906 to 71,954) | 304,299 (142,679 to 329,940) | 251,406 (226,563 to 270,231) |
| Confirm latency p50 (ms) | 2.97 (2.44 to 3.42) | 0.59 (0.52 to 0.70) | 0.70 (0.44 to 0.72) |
| Confirm latency p99 (ms) | 5.43 (3.66 to 6.37) | 0.94 (0.77 to 3.17) | 1.44 (1.29 to 1.62) |
| Confirm latency p99.9 (ms) | 5.99 (4.08 to 6.37) | 0.94 (0.78 to 3.18) | 1.45 (1.29 to 1.62) |
| Consumed msg/s | 60,162 (40,621 to 71,912) | 304,495 (141,211 to 327,240) | 250,364 (226,363 to 268,295) |
| Wall time (s) | 0.01 (0.01 to 0.02) | 0.00 (0.00 to 0.01) | 0.00 (0.00 to 0.00) |
| Broker CPU (s) | 0.01 (0.00 to 0.01) | 0.00 (0.00 to 0.01) | 0.00 (0.00 to 0.02) |
| Broker CPU, average cores | 0.48 (0.00 to 0.91) | 0.00 (0.00 to 3.33) | 0.00 (0.00 to 5.00) |
| Broker CPU-s per 100k msgs | 1.25 (0.00 to 1.25) | 0.00 (0.00 to 1.25) | 0.00 (0.00 to 2.50) |
| RSS before (MiB) | 8.1 (7.9 to 8.1) | 8.1 (7.9 to 8.1) | 24.1 (24.0 to 24.2) |
| RSS peak (MiB) | 9.6 (9.5 to 9.8) | 9.4 (9.3 to 9.7) | 26.8 (26.4 to 26.9) |
| RSS at end (MiB) | 9.6 (9.5 to 9.8) | 9.4 (9.3 to 9.7) | 26.8 (26.4 to 26.9) |
| RSS after the settle pause (MiB) | 9.6 (9.5 to 9.8) | 9.6 (9.6 to 10.0) | 26.9 (26.5 to 27.0) |
| Broker read_bytes (MiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |
| Broker write_bytes per msg | 1,464 (1,372 to 1,505) | 876 (840 to 886) | 870 (840 to 957) |
| cgroup block writes per msg | 1,459 (1,367 to 1,495) | 164 (128 to 205) | 168 (112 to 236) |
| Device flushes (whole disk) | 8 (8 to 8) | 2 (1 to 2) | 2 (1 to 7) |
| Bench client CPU (s) | 0.02 (0.02 to 0.05) | 0.02 (0.01 to 0.02) | 0.02 (0.02 to 0.02) |

### mixed-steady: publish+consume

3500 mixed messages, bodies averaging 413 B, 2 publisher(s) x 256 unconfirmed, 4 consumers

| Metric | arteria | arteria-interval | arteria-cluster |
| --- | ---: | ---: | ---: |
| Published msg/s | 500 (500 to 500) | 500 (500 to 500) | 500 (500 to 500) |
| Confirm latency p50 (ms) | 1.06 (1.05 to 1.06) | 0.03 (0.03 to 0.03) | 0.06 (0.05 to 0.06) |
| Confirm latency p99 (ms) | 1.49 (1.45 to 1.66) | 0.10 (0.10 to 3.72) | 302.96 (279.21 to 319.67) |
| Confirm latency p99.9 (ms) | 4.94 (4.83 to 5.99) | 0.23 (0.16 to 7.58) | 377.27 (340.73 to 448.76) |
| Consumed msg/s | 500 (500 to 500) | 500 (500 to 500) | 500 (500 to 500) |
| Wall time (s) | 7.00 (7.00 to 7.00) | 7.00 (7.00 to 7.00) | 7.00 (7.00 to 7.00) |
| Broker CPU (s) | 0.35 (0.34 to 0.36) | 0.30 (0.28 to 0.31) | 0.30 (0.30 to 0.30) |
| Broker CPU, average cores | 0.05 (0.05 to 0.05) | 0.04 (0.04 to 0.04) | 0.04 (0.04 to 0.04) |
| Broker CPU-s per 100k msgs | 10.00 (9.71 to 10.29) | 8.57 (8.00 to 8.86) | 8.57 (8.57 to 8.57) |
| RSS before (MiB) | 9.5 (9.4 to 9.5) | 9.6 (9.6 to 9.7) | 26.7 (26.5 to 26.8) |
| RSS peak (MiB) | 11.5 (11.5 to 11.6) | 11.9 (11.9 to 12.0) | 29.1 (29.0 to 29.2) |
| RSS at end (MiB) | 11.5 (11.5 to 11.6) | 11.9 (11.9 to 12.0) | 29.1 (29.0 to 29.2) |
| RSS after the settle pause (MiB) | 11.5 (11.5 to 11.6) | 11.9 (11.9 to 12.0) | 29.1 (29.0 to 29.2) |
| Broker read_bytes (MiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) | 0.1 (0.1 to 0.1) |
| Broker write_bytes per msg | 74,140 (72,739 to 74,163) | 6,832 (6,437 to 6,873) | 4,983 (4,889 to 5,244) |
| cgroup block writes per msg | 78,112 (76,716 to 78,143) | 6,816 (6,406 to 6,877) | 5,471 (5,411 to 5,720) |
| Device flushes (whole disk) | 3,521 (3,501 to 3,522) | 126 (111 to 129) | 748 (693 to 753) |
| Bench client CPU (s) | 1.12 (1.11 to 1.42) | 1.18 (1.16 to 1.18) | 1.19 (1.15 to 1.21) |

### mixed-burst: publish+consume

10000 mixed messages, bodies averaging 398 B, 2 publisher(s) x 256 unconfirmed, 4 consumers

| Metric | arteria | arteria-interval | arteria-cluster |
| --- | ---: | ---: | ---: |
| Published msg/s | 101,703 (99,681 to 102,725) | 449,445 (322,118 to 526,638) | 394,805 (341,911 to 406,672) |
| Confirm latency p50 (ms) | 2.27 (2.26 to 2.31) | 0.44 (0.39 to 0.45) | 0.48 (0.46 to 0.49) |
| Confirm latency p99 (ms) | 3.96 (3.78 to 7.32) | 1.29 (0.94 to 7.22) | 2.25 (1.42 to 7.41) |
| Confirm latency p99.9 (ms) | 4.91 (4.04 to 7.71) | 1.64 (1.05 to 7.32) | 2.58 (1.53 to 7.61) |
| Consumed msg/s | 101,684 (99,670 to 102,724) | 448,437 (321,886 to 527,000) | 384,009 (335,699 to 406,731) |
| Wall time (s) | 0.10 (0.10 to 0.10) | 0.02 (0.02 to 0.03) | 0.03 (0.03 to 0.03) |
| Broker CPU (s) | 0.04 (0.03 to 0.04) | 0.02 (0.02 to 0.03) | 0.06 (0.04 to 0.07) |
| Broker CPU, average cores | 0.40 (0.31 to 0.41) | 0.94 (0.91 to 1.05) | 2.22 (1.29 to 2.80) |
| Broker CPU-s per 100k msgs | 0.40 (0.30 to 0.40) | 0.20 (0.20 to 0.30) | 0.60 (0.40 to 0.70) |
| RSS before (MiB) | 11.5 (11.5 to 11.6) | 11.9 (11.9 to 12.0) | 29.1 (29.0 to 29.2) |
| RSS peak (MiB) | 13.8 (13.6 to 13.8) | 14.3 (13.9 to 14.8) | 31.2 (31.1 to 31.4) |
| RSS at end (MiB) | 13.8 (13.6 to 13.8) | 14.3 (13.9 to 14.8) | 31.2 (31.1 to 31.4) |
| RSS after the settle pause (MiB) | 13.8 (13.6 to 13.8) | 14.3 (13.9 to 14.8) | 31.2 (31.1 to 31.4) |
| Broker read_bytes (MiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |
| Broker write_bytes per msg | 1,614 (1,574 to 1,623) | 710 (708 to 714) | 714 (713 to 714) |
| cgroup block writes per msg | 1,609 (1,569 to 1,619) | 12 (11 to 17) | 14 (13 to 14) |
| Device flushes (whole disk) | 81 (81 to 82) | 1 (1 to 1) | 5 (5 to 7) |
| Bench client CPU (s) | 0.22 (0.22 to 0.25) | 0.17 (0.17 to 0.22) | 0.25 (0.23 to 0.28) |

### mixed-backlog: publish+consume

10000 mixed messages, bodies averaging 398 B, 2 publisher(s) x 256 unconfirmed, 2 consumers

| Metric | arteria | arteria-interval | arteria-cluster |
| --- | ---: | ---: | ---: |
| Published msg/s | 97,223 (86,988 to 105,626) | 548,123 (522,143 to 626,850) | 461,236 (400,040 to 506,335) |
| Confirm latency p50 (ms) | 2.15 (2.11 to 2.88) | 0.33 (0.33 to 0.35) | 0.40 (0.39 to 0.51) |
| Confirm latency p99 (ms) | 4.14 (3.72 to 14.88) | 1.30 (0.72 to 1.64) | 1.37 (1.01 to 1.92) |
| Confirm latency p99.9 (ms) | 4.19 (3.73 to 14.90) | 1.38 (0.78 to 1.69) | 1.76 (1.46 to 1.95) |
| Consumed msg/s | 97,232 (86,993 to 105,629) | 548,215 (522,028 to 627,162) | 444,280 (399,654 to 461,223) |
| Wall time (s) | 0.10 (0.10 to 0.12) | 0.02 (0.02 to 0.02) | 0.02 (0.02 to 0.03) |
| Broker CPU (s) | 0.04 (0.02 to 0.04) | 0.02 (0.02 to 0.02) | 0.04 (0.04 to 0.06) |
| Broker CPU, average cores | 0.34 (0.19 to 0.42) | 1.05 (1.00 to 1.25) | 1.82 (1.74 to 2.31) |
| Broker CPU-s per 100k msgs | 0.40 (0.20 to 0.40) | 0.20 (0.20 to 0.20) | 0.40 (0.40 to 0.60) |
| RSS before (MiB) | 13.6 (13.5 to 13.8) | 14.3 (13.9 to 14.6) | 31.2 (31.1 to 31.2) |
| RSS peak (MiB) | 15.1 (14.6 to 15.3) | 15.8 (15.3 to 15.9) | 33.2 (33.1 to 33.6) |
| RSS at end (MiB) | 15.1 (14.6 to 15.3) | 15.8 (15.3 to 15.9) | 33.2 (33.1 to 33.6) |
| RSS after the settle pause (MiB) | 15.1 (14.6 to 15.3) | 15.8 (15.3 to 15.9) | 33.2 (33.2 to 33.6) |
| Broker read_bytes (MiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |
| Broker write_bytes per msg | 1,475 (1,229 to 1,531) | 691 (690 to 698) | 694 (691 to 698) |
| cgroup block writes per msg | 1,489 (1,262 to 1,546) | 16 (11 to 17) | 13 (13 to 18) |
| Device flushes (whole disk) | 84 (81 to 110) | 1 (1 to 1) | 7 (7 to 7) |
| Bench client CPU (s) | 0.15 (0.14 to 0.16) | 0.16 (0.13 to 0.17) | 0.17 (0.17 to 0.21) |

### mixed-backlog: drain

5000 mixed messages, bodies averaging 398 B, 4 consumers draining the backlog

| Metric | arteria | arteria-interval | arteria-cluster |
| --- | ---: | ---: | ---: |
| Consumed msg/s | 538,557 (489,191 to 569,215) | 473,182 (466,949 to 486,474) | 481,315 (418,229 to 506,850) |
| Wall time (s) | 0.01 (0.01 to 0.01) | 0.01 (0.01 to 0.01) | 0.01 (0.01 to 0.01) |
| Broker CPU (s) | 0.00 (0.00 to 0.01) | 0.00 (0.00 to 0.01) | 0.01 (0.01 to 0.02) |
| Broker CPU, average cores | 0.00 (0.00 to 1.00) | 0.00 (0.00 to 0.91) | 0.91 (0.77 to 1.82) |
| Broker CPU-s per 100k msgs | 0.00 (0.00 to 0.20) | 0.00 (0.00 to 0.20) | 0.20 (0.20 to 0.40) |
| RSS before (MiB) | 14.7 (14.6 to 15.1) | 15.8 (15.3 to 16.0) | 33.2 (33.2 to 33.7) |
| RSS peak (MiB) | 16.7 (16.2 to 16.8) | 17.6 (16.9 to 17.6) | 36.1 (36.0 to 36.2) |
| RSS at end (MiB) | 16.7 (16.2 to 16.8) | 17.6 (16.9 to 17.6) | 36.1 (36.0 to 36.2) |
| RSS after the settle pause (MiB) | 16.7 (16.2 to 16.8) | 17.6 (16.9 to 17.6) | 36.1 (36.0 to 36.2) |
| Broker read_bytes (MiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |
| Broker write_bytes per msg | 37 (34 to 38) | 38 (34 to 41) | 39 (39 to 39) |
| cgroup block writes per msg | 0 (0 to 0) | 0 (0 to 10) | 0 (0 to 0) |
| Device flushes (whole disk) | 0 (0 to 0) | 0 (0 to 1) | 0 (0 to 0) |
| Bench client CPU (s) | 0.07 (0.07 to 0.08) | 0.06 (0.06 to 0.07) | 0.07 (0.06 to 0.08) |

### idle-after: idle 2 s

| Metric | arteria | arteria-interval | arteria-cluster |
| --- | ---: | ---: | ---: |
| Broker CPU, average cores | 0.0000 (0.0000 to 0.0000) | 0.0050 (0.0000 to 0.0050) | 0.0000 (0.0000 to 0.0000) |
| RSS (MiB) | 16.7 (16.2 to 16.8) | 16.1 (16.1 to 16.4) | 35.3 (35.2 to 35.5) |
| Threads | 6 (6 to 6) | 28 (28 to 28) | 41 (41 to 42) |
| Broker write_bytes (KiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |

### idle-restarted: idle 2 s

| Metric | arteria | arteria-interval | arteria-cluster |
| --- | ---: | ---: | ---: |
| Broker CPU, average cores | 0.0000 (0.0000 to 0.0050) | 0.0000 (0.0000 to 0.0000) | 0.0000 (0.0000 to 0.0000) |
| RSS (MiB) | 12.6 (12.5 to 12.7) | 12.7 (12.5 to 12.8) | 31.2 (30.9 to 31.3) |
| Threads | 4 (4 to 4) | 4 (4 to 4) | 12 (12 to 12) |
| Broker write_bytes (KiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |

