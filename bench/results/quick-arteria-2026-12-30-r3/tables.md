Each cell is the median of 3 runs, with the range in parentheses.

Broker limits: per broker/node cgroup: CPU 6 CPUs, memory 2048 MiB.

Cluster node data: a: /home/aldo/.cache/arteria-bench/data (/dev/nvme0n1p2[/@/home] btrfs); b: /media/Backup/podman-volume (/dev/sdb1 xfs); c: /media/Storage/arteria-bench (/dev/sdc1 ext4).

### Footprint

| Metric | arteria | arteria-interval | arteria-cluster |
| --- | ---: | ---: | ---: |
| Binary or image size (MB) | 4.5 (4.5 to 4.5) | 4.5 (4.5 to 4.5) | 4.5 (4.5 to 4.5) |
| Start to first accepted connection, empty data (ms) | 9 (9 to 22) | 9 (7 to 22) | 200 (183 to 387) |
| Broker-reported start time (ms) | n/a | n/a | n/a |
| Start on the data left by the runs (ms) | 22 (20 to 33) | 19 (19 to 28) | 156 (143 to 164) |
| Stop after the runs, SIGTERM to exit (ms) | 6 (6 to 43) | 9 (1 to 51) | 37 (5 to 40) |
| Data on disk after the runs, apparent (MiB) | 16.2 (16.2 to 16.2) | 16.2 (16.2 to 16.2) | 16.2 (16.2 to 16.2) |
| Data on disk after the runs, allocated (MiB) | 16.3 (16.3 to 16.3) | 16.3 (16.3 to 16.3) | 20.0 (18.1 to 22.2) |

Arteria binary started directly (no systemd-run), empty data dir, 5 times: median 4.5 ms, min 2.4, max 8.5; RSS at that moment 5.7 MiB.

### idle-start: idle 2 s

| Metric | arteria | arteria-interval | arteria-cluster |
| --- | ---: | ---: | ---: |
| Broker CPU, average cores | 0.0000 (0.0000 to 0.0000) | 0.0000 (0.0000 to 0.0000) | 0.0000 (0.0000 to 0.0000) |
| RSS (MiB) | 7.9 (7.8 to 7.9) | 7.5 (7.5 to 7.6) | 23.4 (23.2 to 23.5) |
| Threads | 4 (4 to 4) | 4 (4 to 4) | 12 (12 to 12) |
| Broker write_bytes (KiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |

### mixed-warmup: publish+consume

800 mixed messages, bodies averaging 397 B, 2 publisher(s) x 256 unconfirmed, 4 consumers

| Metric | arteria | arteria-interval | arteria-cluster |
| --- | ---: | ---: | ---: |
| Published msg/s | 62,481 (43,428 to 64,168) | 275,455 (60,713 to 284,034) | 234,470 (222,005 to 246,108) |
| Confirm latency p50 (ms) | 3.18 (3.12 to 3.67) | 0.71 (0.66 to 0.92) | 0.80 (0.73 to 0.87) |
| Confirm latency p99 (ms) | 4.00 (3.86 to 4.64) | 0.85 (0.80 to 7.66) | 1.29 (1.07 to 1.54) |
| Confirm latency p99.9 (ms) | 4.01 (3.87 to 5.99) | 0.85 (0.81 to 7.73) | 1.30 (1.08 to 1.54) |
| Consumed msg/s | 62,493 (43,464 to 64,220) | 277,508 (60,391 to 283,402) | 231,412 (215,899 to 244,139) |
| Wall time (s) | 0.01 (0.01 to 0.02) | 0.00 (0.00 to 0.01) | 0.00 (0.00 to 0.00) |
| Broker CPU (s) | 0.00 (0.00 to 0.00) | 0.00 (0.00 to 0.00) | 0.00 (0.00 to 0.01) |
| Broker CPU, average cores | 0.00 (0.00 to 0.00) | 0.00 (0.00 to 0.00) | 0.00 (0.00 to 2.50) |
| Broker CPU-s per 100k msgs | 0.00 (0.00 to 0.00) | 0.00 (0.00 to 0.00) | 0.00 (0.00 to 1.25) |
| RSS before (MiB) | 8.1 (8.1 to 8.2) | 8.0 (8.0 to 8.0) | 24.1 (23.8 to 24.2) |
| RSS peak (MiB) | 9.7 (9.6 to 9.8) | 9.4 (9.3 to 9.4) | 26.6 (26.5 to 26.7) |
| RSS at end (MiB) | 9.7 (9.6 to 9.8) | 9.4 (9.3 to 9.4) | 26.6 (26.5 to 26.7) |
| RSS after the settle pause (MiB) | 9.7 (9.6 to 9.8) | 9.6 (9.5 to 9.6) | 26.8 (26.7 to 26.9) |
| Broker read_bytes (MiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |
| Broker write_bytes per msg | 1,649 (1,526 to 1,690) | 876 (840 to 896) | 845 (824 to 886) |
| cgroup block writes per msg | 1,690 (1,521 to 1,710) | 159 (123 to 179) | 122 (83 to 164) |
| Device flushes (whole disk) | 11 (9 to 11) | 2 (1 to 2) | 2 (1 to 4) |
| Bench client CPU (s) | 0.02 (0.02 to 0.06) | 0.02 (0.02 to 0.04) | 0.03 (0.03 to 0.04) |

### mixed-steady: publish+consume

3500 mixed messages, bodies averaging 413 B, 2 publisher(s) x 256 unconfirmed, 4 consumers

| Metric | arteria | arteria-interval | arteria-cluster |
| --- | ---: | ---: | ---: |
| Published msg/s | 500 (500 to 500) | 500 (500 to 500) | 496 (484 to 500) |
| Confirm latency p50 (ms) | 1.05 (1.04 to 1.05) | 0.04 (0.04 to 0.04) | 0.06 (0.06 to 0.07) |
| Confirm latency p99 (ms) | 1.51 (1.47 to 19.08) | 0.12 (0.12 to 3.59) | 287.44 (275.57 to 341.04) |
| Confirm latency p99.9 (ms) | 5.88 (5.86 to 82.27) | 0.17 (0.17 to 7.10) | 385.72 (361.61 to 444.78) |
| Consumed msg/s | 500 (500 to 500) | 500 (500 to 500) | 496 (484 to 500) |
| Wall time (s) | 7.00 (7.00 to 7.00) | 7.00 (7.00 to 7.00) | 7.06 (7.00 to 7.24) |
| Broker CPU (s) | 0.33 (0.33 to 0.34) | 0.32 (0.31 to 0.32) | 0.35 (0.29 to 0.35) |
| Broker CPU, average cores | 0.05 (0.05 to 0.05) | 0.05 (0.04 to 0.05) | 0.05 (0.04 to 0.05) |
| Broker CPU-s per 100k msgs | 9.43 (9.43 to 9.71) | 9.14 (8.86 to 9.14) | 10.00 (8.29 to 10.00) |
| RSS before (MiB) | 9.5 (9.5 to 9.7) | 9.6 (9.5 to 9.6) | 26.8 (26.7 to 26.9) |
| RSS peak (MiB) | 11.4 (11.3 to 11.7) | 11.9 (11.9 to 12.0) | 29.1 (29.1 to 29.2) |
| RSS at end (MiB) | 11.4 (11.3 to 11.7) | 11.9 (11.9 to 12.0) | 29.1 (29.1 to 29.2) |
| RSS after the settle pause (MiB) | 11.4 (11.3 to 11.7) | 11.9 (11.9 to 12.0) | 29.1 (29.1 to 29.2) |
| Broker read_bytes (MiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.1) |
| Broker write_bytes per msg | 72,932 (71,605 to 73,495) | 6,218 (5,932 to 6,770) | 4,307 (3,812 to 4,390) |
| cgroup block writes per msg | 76,917 (75,503 to 77,523) | 6,190 (5,915 to 6,783) | 4,852 (4,378 to 4,919) |
| Device flushes (whole disk) | 3,517 (3,466 to 3,524) | 140 (123 to 152) | 761 (726 to 770) |
| Bench client CPU (s) | 0.90 (0.86 to 1.18) | 0.97 (0.96 to 0.98) | 1.01 (0.99 to 1.02) |

### mixed-burst: publish+consume

10000 mixed messages, bodies averaging 398 B, 2 publisher(s) x 256 unconfirmed, 4 consumers

| Metric | arteria | arteria-interval | arteria-cluster |
| --- | ---: | ---: | ---: |
| Published msg/s | 87,475 (86,655 to 88,096) | 367,313 (233,547 to 386,909) | 418,286 (340,725 to 425,441) |
| Confirm latency p50 (ms) | 2.48 (2.31 to 2.92) | 0.61 (0.55 to 0.65) | 0.48 (0.45 to 0.48) |
| Confirm latency p99 (ms) | 4.28 (4.08 to 8.50) | 1.29 (1.19 to 11.03) | 1.35 (1.28 to 1.55) |
| Confirm latency p99.9 (ms) | 5.08 (4.39 to 8.53) | 1.74 (1.34 to 11.09) | 1.38 (1.37 to 5.70) |
| Consumed msg/s | 87,477 (86,659 to 88,098) | 363,679 (233,442 to 386,625) | 417,235 (340,848 to 424,691) |
| Wall time (s) | 0.12 (0.11 to 0.12) | 0.03 (0.03 to 0.04) | 0.02 (0.02 to 0.03) |
| Broker CPU (s) | 0.06 (0.05 to 0.06) | 0.02 (0.02 to 0.03) | 0.06 (0.05 to 0.06) |
| Broker CPU, average cores | 0.52 (0.44 to 0.52) | 0.74 (0.47 to 1.15) | 2.50 (1.67 to 2.50) |
| Broker CPU-s per 100k msgs | 0.60 (0.50 to 0.60) | 0.20 (0.20 to 0.30) | 0.60 (0.50 to 0.60) |
| RSS before (MiB) | 11.4 (11.3 to 11.7) | 11.9 (11.9 to 12.0) | 29.1 (29.1 to 29.2) |
| RSS peak (MiB) | 13.9 (13.9 to 14.0) | 14.2 (14.2 to 14.6) | 30.9 (30.6 to 31.0) |
| RSS at end (MiB) | 13.9 (13.9 to 14.0) | 14.2 (14.2 to 14.6) | 30.9 (30.6 to 31.0) |
| RSS after the settle pause (MiB) | 13.9 (13.9 to 14.0) | 14.2 (14.2 to 14.6) | 30.9 (30.6 to 31.0) |
| Broker read_bytes (MiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |
| Broker write_bytes per msg | 1,659 (1,645 to 1,697) | 711 (711 to 716) | 714 (711 to 720) |
| cgroup block writes per msg | 1,692 (1,648 to 1,733) | 15 (10 to 18) | 15 (10 to 20) |
| Device flushes (whole disk) | 100 (93 to 106) | 1 (1 to 2) | 6 (5 to 7) |
| Bench client CPU (s) | 0.29 (0.23 to 0.31) | 0.27 (0.26 to 0.33) | 0.30 (0.30 to 0.33) |

### mixed-backlog: publish+consume

10000 mixed messages, bodies averaging 398 B, 2 publisher(s) x 256 unconfirmed, 2 consumers

| Metric | arteria | arteria-interval | arteria-cluster |
| --- | ---: | ---: | ---: |
| Published msg/s | 86,252 (85,580 to 95,223) | 535,661 (415,608 to 618,101) | 481,500 (442,877 to 486,726) |
| Confirm latency p50 (ms) | 3.01 (2.30 to 3.04) | 0.39 (0.31 to 0.43) | 0.40 (0.40 to 0.41) |
| Confirm latency p99 (ms) | 4.05 (3.64 to 4.20) | 1.00 (0.96 to 1.20) | 1.36 (1.26 to 2.32) |
| Confirm latency p99.9 (ms) | 4.17 (4.09 to 4.41) | 1.23 (1.01 to 1.34) | 1.39 (1.30 to 2.40) |
| Consumed msg/s | 86,258 (85,589 to 95,228) | 535,094 (415,204 to 618,491) | 481,629 (442,616 to 488,185) |
| Wall time (s) | 0.12 (0.10 to 0.12) | 0.02 (0.02 to 0.03) | 0.02 (0.02 to 0.02) |
| Broker CPU (s) | 0.04 (0.03 to 0.05) | 0.02 (0.02 to 0.02) | 0.06 (0.05 to 0.06) |
| Broker CPU, average cores | 0.38 (0.26 to 0.43) | 1.05 (0.80 to 1.18) | 2.61 (2.38 to 2.86) |
| Broker CPU-s per 100k msgs | 0.40 (0.30 to 0.50) | 0.20 (0.20 to 0.20) | 0.60 (0.50 to 0.60) |
| RSS before (MiB) | 13.9 (13.9 to 14.1) | 14.2 (13.9 to 14.3) | 30.7 (30.6 to 30.8) |
| RSS peak (MiB) | 15.0 (14.6 to 15.6) | 15.2 (14.8 to 15.4) | 32.8 (32.8 to 32.8) |
| RSS at end (MiB) | 15.0 (14.6 to 15.6) | 15.2 (14.8 to 15.4) | 32.8 (32.8 to 32.8) |
| RSS after the settle pause (MiB) | 15.0 (14.6 to 15.6) | 15.3 (14.9 to 15.5) | 32.8 (32.8 to 32.8) |
| Broker read_bytes (MiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |
| Broker write_bytes per msg | 1,707 (1,629 to 1,732) | 692 (692 to 696) | 695 (694 to 702) |
| cgroup block writes per msg | 1,745 (1,666 to 1,757) | 12 (10 to 17) | 18 (17 to 22) |
| Device flushes (whole disk) | 106 (95 to 107) | 1 (1 to 1) | 7 (7 to 8) |
| Bench client CPU (s) | 0.20 (0.20 to 0.22) | 0.20 (0.18 to 0.23) | 0.23 (0.22 to 0.23) |

### mixed-backlog: drain

5000 mixed messages, bodies averaging 398 B, 4 consumers draining the backlog

| Metric | arteria | arteria-interval | arteria-cluster |
| --- | ---: | ---: | ---: |
| Consumed msg/s | 585,204 (560,573 to 601,897) | 667,199 (483,350 to 728,729) | 550,206 (510,841 to 586,463) |
| Wall time (s) | 0.01 (0.01 to 0.01) | 0.01 (0.01 to 0.01) | 0.01 (0.01 to 0.01) |
| Broker CPU (s) | 0.01 (0.00 to 0.01) | 0.01 (0.00 to 0.01) | 0.03 (0.02 to 0.03) |
| Broker CPU, average cores | 1.00 (0.00 to 1.11) | 0.91 (0.00 to 1.25) | 2.73 (2.22 to 3.00) |
| Broker CPU-s per 100k msgs | 0.20 (0.00 to 0.20) | 0.20 (0.00 to 0.20) | 0.60 (0.40 to 0.60) |
| RSS before (MiB) | 15.0 (14.6 to 15.6) | 15.3 (14.9 to 15.5) | 32.8 (32.8 to 32.9) |
| RSS peak (MiB) | 16.6 (16.4 to 16.8) | 16.7 (16.6 to 16.8) | 34.1 (33.6 to 34.2) |
| RSS at end (MiB) | 16.6 (16.4 to 16.8) | 16.7 (16.6 to 16.8) | 34.1 (33.6 to 34.2) |
| RSS after the settle pause (MiB) | 16.6 (16.4 to 16.8) | 16.7 (16.6 to 16.8) | 34.1 (33.6 to 34.2) |
| Broker read_bytes (MiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |
| Broker write_bytes per msg | 37 (36 to 38) | 37 (34 to 37) | 39 (38 to 39) |
| cgroup block writes per msg | 0 (0 to 0) | 0 (0 to 0) | 0 (0 to 0) |
| Device flushes (whole disk) | 0 (0 to 0) | 0 (0 to 0) | 0 (0 to 0) |
| Bench client CPU (s) | 0.10 (0.09 to 0.11) | 0.10 (0.09 to 0.10) | 0.12 (0.11 to 0.12) |

### idle-after: idle 2 s

| Metric | arteria | arteria-interval | arteria-cluster |
| --- | ---: | ---: | ---: |
| Broker CPU, average cores | 0.0050 (0.0000 to 0.0050) | 0.0050 (0.0000 to 0.0050) | 0.0050 (0.0000 to 0.0050) |
| RSS (MiB) | 15.8 (15.5 to 15.8) | 15.8 (15.4 to 15.9) | 33.8 (33.3 to 33.9) |
| Threads | 7 (6 to 9) | 28 (28 to 28) | 41 (41 to 42) |
| Broker write_bytes (KiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |

### idle-restarted: idle 2 s

| Metric | arteria | arteria-interval | arteria-cluster |
| --- | ---: | ---: | ---: |
| Broker CPU, average cores | 0.0000 (0.0000 to 0.0000) | 0.0000 (0.0000 to 0.0000) | 0.0000 (0.0000 to 0.0000) |
| RSS (MiB) | 12.6 (12.5 to 12.7) | 12.6 (12.4 to 12.6) | 31.2 (31.1 to 31.3) |
| Threads | 4 (4 to 4) | 4 (4 to 4) | 12 (12 to 12) |
| Broker write_bytes (KiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |

