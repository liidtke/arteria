Each cell is the median of 3 runs, with the range in parentheses.

Broker limits: per broker/node cgroup: CPU 6 CPUs, memory 2048 MiB.

Cluster node data: a: /home/aldo/.cache/arteria-bench/data (/dev/nvme0n1p2[/@/home] btrfs); b: /media/Backup/podman-volume (/dev/sdb1 xfs); c: /media/Storage/arteria-bench (/dev/sdc1 ext4).

### Footprint

| Metric | arteria | arteria-interval | arteria-cluster | kafka | kafka-cluster |
| --- | ---: | ---: | ---: | ---: | ---: |
| Binary or image size (MB) | 3.3 (3.3 to 3.3) | 3.3 (3.3 to 3.3) | 3.3 (3.3 to 3.3) | 460.4 (460.4 to 460.4) | 460.4 (460.4 to 460.4) |
| Start to first accepted connection, empty data (ms) | 9 (9 to 13) | 9 (9 to 22) | 359 (171 to 396) | 1,502 (1,491 to 1,506) | 3,529 (3,178 to 3,561) |
| Broker-reported start time (ms) | n/a | n/a | n/a | n/a | n/a |
| Start on the data left by the runs (ms) | 31 (28 to 34) | 28 (20 to 30) | 156 (155 to 173) | 1,523 (1,500 to 1,563) | 3,572 (3,393 to 5,557) |
| Stop after the runs, SIGTERM to exit (ms) | 37 (30 to 41) | 40 (2 to 47) | 31 (3 to 46) | 989 (928 to 1,040) | 7,068 (6,529 to 11,915) |
| Data on disk after the runs, apparent (MiB) | 16.2 (16.2 to 16.2) | 16.2 (16.2 to 16.2) | 16.2 (16.2 to 16.2) | 874.3 (874.3 to 874.3) | 1,154.3 (1,154.3 to 1,154.3) |
| Data on disk after the runs, allocated (MiB) | 16.2 (16.2 to 16.2) | 16.2 (16.2 to 16.2) | 20.6 (20.2 to 20.7) | 15.0 (15.0 to 15.0) | 17.9 (15.7 to 20.7) |

Arteria binary started directly (no systemd-run), empty data dir, 5 times: median 4.6 ms, min 3.9, max 5.0; RSS at that moment 7.2 MiB.

### idle-start: idle 2 s

| Metric | arteria | arteria-interval | arteria-cluster | kafka | kafka-cluster |
| --- | ---: | ---: | ---: | ---: | ---: |
| Broker CPU, average cores | 0.0000 (0.0000 to 0.0000) | 0.0000 (0.0000 to 0.0000) | 0.0000 (0.0000 to 0.0000) | 0.0300 (0.0250 to 0.0300) | 0.0900 (0.0600 to 0.1199) |
| RSS (MiB) | 7.3 (7.2 to 7.3) | 7.3 (7.3 to 7.3) | 22.0 (21.8 to 22.0) | 366.3 (365.4 to 366.9) | 1,217.8 (1,151.2 to 1,341.3) |
| Threads | 3 (3 to 3) | 3 (3 to 3) | 9 (9 to 9) | 110 (109 to 110) | 327 (327 to 327) |
| Broker write_bytes (KiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) | 208.0 (208.0 to 208.0) | 304.0 (304.0 to 308.0) |

### mixed-warmup: publish+consume

800 mixed messages, bodies averaging 397 B, 2 publisher(s) x 256 unconfirmed, 4 consumers

| Metric | arteria | arteria-interval | arteria-cluster | kafka | kafka-cluster |
| --- | ---: | ---: | ---: | ---: | ---: |
| Published msg/s | 59,401 (36,749 to 75,009) | 143,999 (133,568 to 146,246) | 139,624 (119,980 to 177,880) | 22,538 (19,780 to 24,819) | 549 (360 to 586) |
| Confirm latency p50 (ms) | 2.96 (2.74 to 3.42) | 1.53 (1.21 to 1.58) | 1.35 (0.94 to 1.62) | 7.58 (6.92 to 7.77) | 7.33 (7.28 to 284.87) |
| Confirm latency p99 (ms) | 4.72 (3.47 to 5.42) | 2.12 (2.03 to 2.31) | 2.07 (1.52 to 2.24) | 18.23 (16.56 to 19.51) | 1,435.82 (1,321.22 to 2,205.86) |
| Confirm latency p99.9 (ms) | 4.82 (3.70 to 6.54) | 2.12 (2.03 to 2.32) | 2.07 (1.52 to 2.24) | 19.63 (18.79 to 20.38) | 1,435.93 (1,327.29 to 2,207.54) |
| Consumed msg/s | 59,064 (36,630 to 74,788) | 132,413 (127,910 to 143,381) | 140,788 (119,449 to 179,055) | 252 (251 to 252) | 237 (222 to 238) |
| Wall time (s) | 0.01 (0.01 to 0.02) | 0.01 (0.01 to 0.01) | 0.01 (0.01 to 0.01) | 3.18 (3.18 to 3.19) | 3.38 (3.36 to 3.60) |
| Broker CPU (s) | 0.01 (0.01 to 0.01) | 0.00 (0.00 to 0.00) | 0.01 (0.01 to 0.03) | 0.58 (0.46 to 0.59) | 1.79 (1.66 to 1.98) |
| Broker CPU, average cores | 0.71 (0.42 to 0.91) | 0.00 (0.00 to 0.00) | 2.00 (1.67 to 4.29) | 0.18 (0.14 to 0.19) | 0.53 (0.46 to 0.59) |
| Broker CPU-s per 100k msgs | 1.25 (1.25 to 1.25) | 0.00 (0.00 to 0.00) | 1.25 (1.25 to 3.75) | 72.50 (57.50 to 73.75) | 223.75 (207.50 to 247.50) |
| RSS before (MiB) | 7.4 (7.4 to 7.4) | 7.4 (7.4 to 7.4) | 22.3 (22.1 to 22.3) | 376.6 (376.0 to 379.1) | 1,239.0 (1,153.4 to 1,361.8) |
| RSS peak (MiB) | 8.6 (8.6 to 8.7) | 8.6 (8.6 to 8.6) | 23.9 (23.7 to 23.9) | 393.8 (390.1 to 405.2) | 1,311.6 (1,227.0 to 1,465.0) |
| RSS at end (MiB) | 8.6 (8.6 to 8.7) | 8.6 (8.6 to 8.6) | 23.9 (23.7 to 23.9) | 393.8 (390.1 to 405.2) | 1,311.6 (1,227.0 to 1,465.0) |
| RSS after the settle pause (MiB) | 8.6 (8.6 to 8.7) | 8.6 (8.6 to 8.6) | 23.9 (23.7 to 23.9) | 399.2 (393.6 to 408.7) | 1,322.2 (1,237.8 to 1,476.2) |
| Broker read_bytes (MiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |
| Broker write_bytes per msg | 1,603 (1,577 to 1,741) | 901 (881 to 927) | 799 (799 to 799) | 2,995 (2,990 to 3,123) | 2,929 (2,898 to 3,057) |
| cgroup block writes per msg | 1,613 (1,577 to 1,751) | 200 (184 to 256) | 118 (106 to 125) | 2,355 (2,350 to 2,519) | 2,467 (2,461 to 2,602) |
| Device flushes (whole disk) | 10 (8 to 11) | 1 (0 to 2) | 3 (3 to 3) | 33 (33 to 35) | 230 (230 to 235) |
| Bench client CPU (s) | 0.04 (0.04 to 0.07) | 0.04 (0.03 to 0.04) | 0.04 (0.03 to 0.05) | 0.03 (0.03 to 0.06) | 0.04 (0.04 to 0.04) |

### mixed-steady: publish+consume

3500 mixed messages, bodies averaging 413 B, 2 publisher(s) x 256 unconfirmed, 4 consumers

| Metric | arteria | arteria-interval | arteria-cluster | kafka | kafka-cluster |
| --- | ---: | ---: | ---: | ---: | ---: |
| Published msg/s | 500 (500 to 500) | 500 (500 to 500) | 500 (500 to 500) | 500 (500 to 500) | 500 (500 to 500) |
| Confirm latency p50 (ms) | 1.05 (1.04 to 1.05) | 0.04 (0.04 to 0.05) | 0.05 (0.05 to 0.05) | 5.37 (5.34 to 5.37) | 5.39 (5.37 to 5.41) |
| Confirm latency p99 (ms) | 1.44 (1.43 to 2.00) | 0.11 (0.10 to 0.12) | 0.15 (0.14 to 0.16) | 6.24 (6.22 to 6.28) | 6.32 (6.24 to 6.38) |
| Confirm latency p99.9 (ms) | 4.85 (4.79 to 5.85) | 0.17 (0.17 to 0.18) | 29.56 (21.88 to 40.67) | 6.76 (6.71 to 6.96) | 6.86 (6.82 to 7.35) |
| Consumed msg/s | 500 (500 to 500) | 500 (500 to 500) | 500 (500 to 500) | 500 (500 to 500) | 500 (500 to 500) |
| Wall time (s) | 7.00 (7.00 to 7.00) | 7.00 (7.00 to 7.00) | 7.00 (7.00 to 7.00) | 7.00 (7.00 to 7.00) | 7.00 (7.00 to 7.00) |
| Broker CPU (s) | 0.34 (0.33 to 0.35) | 0.17 (0.16 to 0.18) | 0.29 (0.29 to 0.31) | 2.95 (2.83 to 3.03) | 5.14 (4.79 to 5.27) |
| Broker CPU, average cores | 0.05 (0.05 to 0.05) | 0.02 (0.02 to 0.03) | 0.04 (0.04 to 0.04) | 0.42 (0.40 to 0.43) | 0.73 (0.68 to 0.75) |
| Broker CPU-s per 100k msgs | 9.71 (9.43 to 10.00) | 4.86 (4.57 to 5.14) | 8.29 (8.29 to 8.86) | 84.29 (80.86 to 86.57) | 146.86 (136.86 to 150.57) |
| RSS before (MiB) | 8.5 (8.4 to 8.6) | 8.6 (8.6 to 8.6) | 23.9 (23.7 to 23.9) | 397.7 (396.8 to 397.9) | 1,335.5 (1,246.1 to 1,486.2) |
| RSS peak (MiB) | 9.5 (9.5 to 9.5) | 9.6 (9.6 to 9.6) | 25.2 (25.0 to 25.2) | 521.9 (518.1 to 534.3) | 1,493.1 (1,390.5 to 1,598.5) |
| RSS at end (MiB) | 9.5 (9.5 to 9.5) | 9.6 (9.6 to 9.6) | 25.2 (25.0 to 25.2) | 521.9 (518.1 to 534.3) | 1,493.1 (1,370.8 to 1,593.2) |
| RSS after the settle pause (MiB) | 9.5 (9.5 to 9.5) | 9.6 (9.6 to 9.6) | 25.2 (25.0 to 25.2) | 524.0 (520.2 to 538.4) | 1,496.0 (1,379.1 to 1,597.4) |
| Broker read_bytes (MiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |
| Broker write_bytes per msg | 78,916 (75,446 to 81,376) | 3,022 (2,977 to 4,048) | 2,215 (2,205 to 3,214) | 915 (914 to 1,080) | 1,104 (1,102 to 1,109) |
| cgroup block writes per msg | 83,043 (79,555 to 85,512) | 3,131 (3,092 to 4,157) | 2,586 (2,535 to 3,590) | 185 (185 to 345) | 396 (395 to 403) |
| Device flushes (whole disk) | 3,539 (3,534 to 3,553) | 119 (118 to 122) | 645 (643 to 651) | 23 (16 to 28) | 195 (193 to 197) |
| Bench client CPU (s) | 0.94 (0.92 to 1.21) | 1.05 (0.96 to 1.11) | 1.05 (1.05 to 1.06) | 0.86 (0.83 to 0.87) | 0.95 (0.86 to 0.96) |

### mixed-burst: publish+consume

10000 mixed messages, bodies averaging 398 B, 2 publisher(s) x 256 unconfirmed, 4 consumers

| Metric | arteria | arteria-interval | arteria-cluster | kafka | kafka-cluster |
| --- | ---: | ---: | ---: | ---: | ---: |
| Published msg/s | 78,991 (63,585 to 81,709) | 173,926 (170,924 to 174,950) | 190,588 (188,629 to 190,944) | 31,456 (31,389 to 43,766) | 43,774 (43,370 to 44,137) |
| Confirm latency p50 (ms) | 3.04 (2.85 to 3.67) | 1.39 (1.33 to 1.41) | 1.24 (1.20 to 1.26) | 5.46 (5.43 to 5.47) | 5.51 (5.44 to 5.55) |
| Confirm latency p99 (ms) | 5.32 (4.38 to 6.87) | 1.89 (1.87 to 1.96) | 1.96 (1.90 to 2.11) | 101.31 (10.86 to 101.80) | 6.70 (6.37 to 8.22) |
| Confirm latency p99.9 (ms) | 6.65 (4.49 to 6.91) | 2.04 (1.98 to 2.19) | 2.33 (2.19 to 2.57) | 102.17 (11.60 to 103.10) | 6.84 (6.79 to 8.55) |
| Consumed msg/s | 78,888 (63,589 to 81,704) | 173,118 (168,691 to 173,467) | 190,327 (188,620 to 190,426) | 31,452 (31,383 to 43,708) | 43,758 (43,328 to 44,118) |
| Wall time (s) | 0.13 (0.12 to 0.16) | 0.06 (0.06 to 0.06) | 0.05 (0.05 to 0.05) | 0.32 (0.23 to 0.32) | 0.23 (0.23 to 0.23) |
| Broker CPU (s) | 0.07 (0.07 to 0.08) | 0.06 (0.05 to 0.06) | 0.14 (0.13 to 0.15) | 0.14 (0.13 to 0.18) | 0.24 (0.23 to 0.36) |
| Broker CPU, average cores | 0.55 (0.45 to 0.65) | 1.00 (0.86 to 1.03) | 2.64 (2.41 to 2.83) | 0.56 (0.44 to 0.57) | 1.06 (1.00 to 1.57) |
| Broker CPU-s per 100k msgs | 0.70 (0.70 to 0.80) | 0.60 (0.50 to 0.60) | 1.40 (1.30 to 1.50) | 1.40 (1.30 to 1.80) | 2.40 (2.30 to 3.60) |
| RSS before (MiB) | 9.5 (9.5 to 9.5) | 9.6 (9.6 to 9.6) | 25.2 (25.0 to 25.2) | 519.4 (516.0 to 527.0) | 1,498.6 (1,385.8 to 1,602.1) |
| RSS peak (MiB) | 11.2 (11.1 to 11.3) | 11.2 (11.2 to 11.3) | 27.6 (27.5 to 27.8) | 542.4 (537.6 to 549.2) | 1,524.2 (1,419.2 to 1,626.7) |
| RSS at end (MiB) | 11.2 (11.1 to 11.3) | 11.2 (11.2 to 11.3) | 27.6 (27.5 to 27.8) | 542.4 (537.6 to 549.2) | 1,524.2 (1,419.2 to 1,626.7) |
| RSS after the settle pause (MiB) | 11.2 (11.1 to 11.3) | 11.2 (11.2 to 11.3) | 27.6 (27.5 to 27.8) | 544.5 (540.7 to 563.3) | 1,527.9 (1,425.6 to 1,633.9) |
| Broker read_bytes (MiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |
| Broker write_bytes per msg | 1,713 (1,250 to 1,722) | 713 (706 to 713) | 702 (701 to 705) | 617 (609 to 620) | 609 (609 to 609) |
| cgroup block writes per msg | 1,732 (1,272 to 1,759) | 19 (10 to 51) | 6 (6 to 10) | 11 (0 to 11) | 0 (0 to 0) |
| Device flushes (whole disk) | 100 (93 to 118) | 2 (1 to 2) | 3 (3 to 3) | 3 (0 to 3) | 0 (0 to 0) |
| Bench client CPU (s) | 0.53 (0.48 to 0.55) | 0.51 (0.45 to 0.51) | 0.46 (0.45 to 0.51) | 0.23 (0.22 to 0.24) | 0.20 (0.20 to 0.22) |

### mixed-backlog: publish+consume

10000 mixed messages, bodies averaging 398 B, 2 publisher(s) x 256 unconfirmed, 2 consumers

| Metric | arteria | arteria-interval | arteria-cluster | kafka | kafka-cluster |
| --- | ---: | ---: | ---: | ---: | ---: |
| Published msg/s | 94,808 (67,916 to 99,059) | 286,473 (217,990 to 289,899) | 209,024 (192,433 to 216,854) | 44,292 (31,608 to 44,479) | 44,344 (44,303 to 44,639) |
| Confirm latency p50 (ms) | 2.26 (2.14 to 3.34) | 0.77 (0.75 to 0.77) | 1.11 (1.03 to 1.12) | 5.38 (5.34 to 5.46) | 5.43 (5.39 to 5.43) |
| Confirm latency p99 (ms) | 4.50 (3.55 to 6.84) | 1.25 (1.17 to 1.37) | 4.29 (2.03 to 7.19) | 6.56 (6.54 to 101.44) | 7.22 (6.35 to 13.11) |
| Confirm latency p99.9 (ms) | 4.58 (3.56 to 6.96) | 1.35 (1.22 to 12.15) | 4.36 (2.20 to 7.89) | 6.73 (6.71 to 101.84) | 7.46 (6.69 to 13.20) |
| Consumed msg/s | 94,805 (67,800 to 98,931) | 285,900 (216,865 to 289,059) | 209,160 (192,802 to 217,173) | 44,284 (31,604 to 44,472) | 44,329 (44,318 to 44,618) |
| Wall time (s) | 0.11 (0.10 to 0.15) | 0.04 (0.03 to 0.05) | 0.05 (0.05 to 0.05) | 0.23 (0.23 to 0.32) | 0.23 (0.23 to 0.23) |
| Broker CPU (s) | 0.05 (0.05 to 0.05) | 0.04 (0.03 to 0.04) | 0.10 (0.09 to 0.12) | 0.21 (0.12 to 0.26) | 0.19 (0.18 to 0.20) |
| Broker CPU, average cores | 0.47 (0.34 to 0.49) | 0.86 (0.85 to 1.18) | 2.08 (1.91 to 2.26) | 0.82 (0.53 to 0.93) | 0.84 (0.80 to 0.88) |
| Broker CPU-s per 100k msgs | 0.50 (0.50 to 0.50) | 0.40 (0.30 to 0.40) | 1.00 (0.90 to 1.20) | 2.10 (1.20 to 2.60) | 1.90 (1.80 to 2.00) |
| RSS before (MiB) | 11.1 (11.0 to 11.2) | 11.2 (11.2 to 11.3) | 27.5 (27.2 to 27.6) | 544.6 (541.1 to 565.5) | 1,521.3 (1,417.6 to 1,620.0) |
| RSS peak (MiB) | 12.4 (11.9 to 12.7) | 12.0 (11.9 to 12.1) | 29.0 (28.6 to 29.2) | 575.5 (573.3 to 581.9) | 1,538.6 (1,434.0 to 1,641.2) |
| RSS at end (MiB) | 12.4 (11.9 to 12.7) | 12.0 (11.9 to 12.1) | 29.0 (28.6 to 29.2) | 575.5 (573.3 to 581.9) | 1,538.4 (1,434.0 to 1,641.2) |
| RSS after the settle pause (MiB) | 12.4 (11.9 to 12.7) | 12.1 (11.9 to 12.1) | 29.0 (28.6 to 29.2) | 575.3 (572.0 to 585.9) | 1,538.9 (1,440.1 to 1,643.3) |
| Broker read_bytes (MiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |
| Broker write_bytes per msg | 1,683 (1,450 to 1,784) | 688 (682 to 693) | 682 (682 to 682) | 608 (607 to 611) | 629 (608 to 631) |
| cgroup block writes per msg | 1,699 (1,470 to 1,804) | 12 (6 to 18) | 7 (6 to 10) | 0 (0 to 4) | 23 (0 to 26) |
| Device flushes (whole disk) | 94 (84 to 95) | 1 (1 to 2) | 3 (3 to 3) | 0 (0 to 1) | 19 (6 to 19) |
| Bench client CPU (s) | 0.31 (0.31 to 0.33) | 0.33 (0.30 to 0.33) | 0.28 (0.26 to 0.28) | 0.19 (0.18 to 0.20) | 0.17 (0.17 to 0.19) |

### mixed-backlog: drain

5000 mixed messages, bodies averaging 398 B, 4 consumers draining the backlog

| Metric | arteria | arteria-interval | arteria-cluster | kafka | kafka-cluster |
| --- | ---: | ---: | ---: | ---: | ---: |
| Consumed msg/s | 222,925 (187,474 to 236,609) | 215,339 (200,433 to 237,345) | 158,083 (142,570 to 161,893) | 84,267 (82,208 to 86,684) | 82,510 (81,394 to 83,490) |
| Wall time (s) | 0.02 (0.02 to 0.03) | 0.02 (0.02 to 0.03) | 0.03 (0.03 to 0.04) | 0.06 (0.06 to 0.06) | 0.06 (0.06 to 0.06) |
| Broker CPU (s) | 0.03 (0.03 to 0.03) | 0.02 (0.02 to 0.02) | 0.08 (0.05 to 0.09) | 0.02 (0.02 to 0.03) | 0.05 (0.04 to 0.05) |
| Broker CPU, average cores | 1.30 (1.11 to 1.36) | 0.83 (0.80 to 0.91) | 2.29 (1.56 to 2.81) | 0.34 (0.34 to 0.49) | 0.81 (0.66 to 0.82) |
| Broker CPU-s per 100k msgs | 0.60 (0.60 to 0.60) | 0.40 (0.40 to 0.40) | 1.60 (1.00 to 1.80) | 0.40 (0.40 to 0.60) | 1.00 (0.80 to 1.00) |
| RSS before (MiB) | 11.9 (11.6 to 12.7) | 12.1 (11.9 to 12.1) | 29.0 (28.6 to 29.2) | 565.5 (561.1 to 573.1) | 1,541.1 (1,440.4 to 1,671.2) |
| RSS peak (MiB) | 13.3 (13.1 to 13.6) | 13.1 (13.1 to 13.2) | 30.3 (30.3 to 30.9) | 567.6 (561.2 to 573.2) | 1,543.3 (1,442.6 to 1,671.2) |
| RSS at end (MiB) | 13.3 (13.1 to 13.6) | 13.1 (13.1 to 13.2) | 30.3 (30.3 to 30.9) | 567.6 (561.2 to 573.2) | 1,543.3 (1,442.6 to 1,661.8) |
| RSS after the settle pause (MiB) | 13.3 (13.1 to 13.6) | 13.2 (13.1 to 13.2) | 30.3 (30.3 to 30.9) | 567.7 (565.4 to 577.3) | 1,537.6 (1,448.8 to 1,666.0) |
| Broker read_bytes (MiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |
| Broker write_bytes per msg | 34 (34 to 35) | 39 (33 to 47) | 39 (37 to 39) | 1 (1 to 1) | 1 (1 to 1) |
| cgroup block writes per msg | 0 (0 to 0) | 0 (0 to 9) | 1 (0 to 1) | 0 (0 to 0) | 0 (0 to 1) |
| Device flushes (whole disk) | 0 (0 to 0) | 0 (0 to 1) | 2 (0 to 2) | 0 (0 to 0) | 0 (0 to 2) |
| Bench client CPU (s) | 0.13 (0.13 to 0.14) | 0.14 (0.13 to 0.15) | 0.17 (0.16 to 0.17) | 0.02 (0.02 to 0.02) | 0.02 (0.02 to 0.03) |

### idle-after: idle 2 s

| Metric | arteria | arteria-interval | arteria-cluster | kafka | kafka-cluster |
| --- | ---: | ---: | ---: | ---: | ---: |
| Broker CPU, average cores | 0.0000 (0.0000 to 0.0050) | 0.0000 (0.0000 to 0.0000) | 0.0050 (0.0000 to 0.0100) | 0.0100 (0.0100 to 0.0100) | 0.0700 (0.0650 to 0.1749) |
| RSS (MiB) | 13.3 (13.1 to 13.6) | 13.2 (13.1 to 13.2) | 30.3 (30.3 to 30.9) | 567.8 (565.5 to 577.4) | 1,554.7 (1,450.7 to 1,652.9) |
| Threads | 5 (5 to 5) | 8 (8 to 9) | 14 (14 to 14) | 112 (112 to 112) | 341 (341 to 342) |
| Broker write_bytes (KiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) | 248.0 (144.0 to 280.0) | 428.0 (420.0 to 508.0) |

### idle-restarted: idle 2 s

| Metric | arteria | arteria-interval | arteria-cluster | kafka | kafka-cluster |
| --- | ---: | ---: | ---: | ---: | ---: |
| Broker CPU, average cores | 0.0000 (0.0000 to 0.0000) | 0.0000 (0.0000 to 0.0000) | 0.0000 (0.0000 to 0.0050) | 0.0450 (0.0400 to 0.0500) | 0.1049 (0.1000 to 0.1799) |
| RSS (MiB) | 11.4 (11.4 to 11.4) | 11.4 (11.4 to 11.4) | 29.4 (29.3 to 29.5) | 401.1 (400.1 to 404.9) | 1,158.8 (1,118.5 to 1,935.0) |
| Threads | 3 (3 to 3) | 3 (3 to 3) | 9 (9 to 9) | 111 (110 to 111) | 331 (331 to 332) |
| Broker write_bytes (KiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) | 276.0 (276.0 to 488.0) | 348.0 (336.0 to 652.0) |

