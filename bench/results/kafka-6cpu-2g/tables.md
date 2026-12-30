Each cell is the median of 3 runs, with the range in parentheses.

Broker limits: per broker cgroup: CPU 6 CPUs, memory 2048 MiB.

### Footprint

| Metric | arteria | arteria-interval | kafka |
| --- | ---: | ---: | ---: |
| Binary or image size (MB) | 3.3 (3.3 to 3.3) | 3.3 (3.3 to 3.3) | 460.4 (460.4 to 460.4) |
| Start to first accepted connection, empty data (ms) | 9 (9 to 21) | 17 (16 to 21) | 1,491 (1,466 to 1,518) |
| Broker-reported start time (ms) | n/a | n/a | n/a |
| Start on the data left by the runs (ms) | 26 (22 to 36) | 26 (22 to 34) | 1,582 (1,572 to 1,599) |
| Stop after the runs, SIGTERM to exit (ms) | 36 (10 to 49) | 27 (1 to 48) | 1,054 (1,037 to 1,065) |
| Data on disk after the runs, apparent (MiB) | 16.2 (16.2 to 16.2) | 16.2 (16.2 to 16.2) | 1,754.3 (1,754.3 to 1,754.3) |
| Data on disk after the runs, allocated (MiB) | 16.2 (16.2 to 16.2) | 16.2 (16.2 to 16.2) | 15.3 (15.3 to 15.4) |

Arteria binary started directly (no systemd-run), empty data dir, 5 times: median 4.5 ms, min 4.5, max 8.3; RSS at that moment 5.0 MiB.

### idle-start: idle 2 s

| Metric | arteria | arteria-interval | kafka |
| --- | ---: | ---: | ---: |
| Broker CPU, average cores | 0.0000 (0.0000 to 0.0000) | 0.0000 (0.0000 to 0.0000) | 0.0200 (0.0150 to 0.0250) |
| RSS (MiB) | 7.1 (7.0 to 7.1) | 7.1 (7.0 to 7.2) | 366.8 (363.5 to 367.7) |
| Threads | 3 (3 to 3) | 3 (3 to 3) | 109 (109 to 110) |
| Broker write_bytes (KiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) | 208.0 (208.0 to 272.0) |

### mixed-warmup: publish+consume

800 mixed messages, bodies averaging 397 B, 2 publisher(s) x 256 unconfirmed, 4 consumers

| Metric | arteria | arteria-interval | kafka |
| --- | ---: | ---: | ---: |
| Published msg/s | 43,722 (42,949 to 70,443) | 141,667 (117,424 to 158,282) | 20,098 (6,921 to 21,461) |
| Confirm latency p50 (ms) | 3.01 (2.50 to 3.46) | 1.36 (1.35 to 1.50) | 7.86 (6.78 to 8.03) |
| Confirm latency p99 (ms) | 4.16 (3.82 to 8.54) | 2.34 (1.81 to 2.86) | 17.97 (15.76 to 107.75) |
| Confirm latency p99.9 (ms) | 6.58 (3.93 to 9.95) | 2.34 (1.82 to 2.87) | 18.02 (17.16 to 108.32) |
| Consumed msg/s | 42,734 (42,378 to 70,086) | 120,726 (115,740 to 140,322) | 252 (252 to 252) |
| Wall time (s) | 0.02 (0.01 to 0.02) | 0.01 (0.01 to 0.01) | 3.18 (3.18 to 3.18) |
| Broker CPU (s) | 0.01 (0.01 to 0.01) | 0.01 (0.00 to 0.01) | 0.78 (0.77 to 0.84) |
| Broker CPU, average cores | 0.50 (0.48 to 0.83) | 1.43 (0.00 to 1.67) | 0.25 (0.24 to 0.26) |
| Broker CPU-s per 100k msgs | 1.25 (1.25 to 1.25) | 1.25 (0.00 to 1.25) | 97.50 (96.25 to 105.00) |
| RSS before (MiB) | 7.2 (7.2 to 7.3) | 7.3 (7.2 to 7.3) | 378.5 (375.8 to 379.6) |
| RSS peak (MiB) | 8.4 (8.3 to 8.4) | 8.4 (8.4 to 8.5) | 415.0 (414.8 to 416.9) |
| RSS at end (MiB) | 8.4 (8.3 to 8.4) | 8.4 (8.4 to 8.5) | 415.0 (414.8 to 416.9) |
| RSS after the settle pause (MiB) | 8.4 (8.3 to 8.4) | 8.4 (8.4 to 8.5) | 420.6 (416.4 to 422.5) |
| Broker read_bytes (MiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |
| Broker write_bytes per msg | 1,516 (1,403 to 1,556) | 881 (860 to 978) | 15,887 (15,406 to 16,461) |
| cgroup block writes per msg | 1,516 (1,439 to 1,562) | 159 (97 to 189) | 15,380 (14,940 to 15,969) |
| Device flushes (whole disk) | 9 (8 to 9) | 2 (2 to 2) | 212 (203 to 214) |
| Bench client CPU (s) | 0.06 (0.04 to 0.07) | 0.04 (0.03 to 0.04) | 0.03 (0.03 to 0.05) |

### mixed-steady: publish+consume

3500 mixed messages, bodies averaging 413 B, 2 publisher(s) x 256 unconfirmed, 4 consumers

| Metric | arteria | arteria-interval | kafka |
| --- | ---: | ---: | ---: |
| Published msg/s | 500 (500 to 500) | 500 (500 to 500) | 500 (500 to 500) |
| Confirm latency p50 (ms) | 1.04 (1.04 to 1.62) | 0.04 (0.04 to 0.04) | 5.34 (5.34 to 5.35) |
| Confirm latency p99 (ms) | 1.61 (1.43 to 8.76) | 0.10 (0.09 to 0.11) | 6.25 (6.24 to 6.32) |
| Confirm latency p99.9 (ms) | 4.92 (4.79 to 71.99) | 0.15 (0.14 to 0.16) | 6.89 (6.83 to 6.96) |
| Consumed msg/s | 500 (500 to 500) | 500 (500 to 500) | 500 (500 to 500) |
| Wall time (s) | 7.00 (7.00 to 7.00) | 7.00 (7.00 to 7.00) | 7.00 (7.00 to 7.00) |
| Broker CPU (s) | 0.32 (0.31 to 0.34) | 0.15 (0.15 to 0.16) | 2.71 (2.59 to 2.72) |
| Broker CPU, average cores | 0.05 (0.04 to 0.05) | 0.02 (0.02 to 0.02) | 0.39 (0.37 to 0.39) |
| Broker CPU-s per 100k msgs | 9.14 (8.86 to 9.71) | 4.29 (4.29 to 4.57) | 77.43 (74.00 to 77.71) |
| RSS before (MiB) | 8.4 (8.1 to 8.4) | 8.4 (8.4 to 8.5) | 409.6 (409.0 to 409.9) |
| RSS peak (MiB) | 9.3 (9.1 to 9.4) | 9.4 (9.3 to 9.5) | 531.6 (531.5 to 533.1) |
| RSS at end (MiB) | 9.3 (9.1 to 9.4) | 9.4 (9.3 to 9.5) | 531.6 (531.5 to 533.1) |
| RSS after the settle pause (MiB) | 9.3 (9.1 to 9.4) | 9.4 (9.3 to 9.5) | 535.6 (535.1 to 535.7) |
| Broker read_bytes (MiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |
| Broker write_bytes per msg | 81,143 (75,246 to 81,816) | 3,560 (3,012 to 4,156) | 1,005 (913 to 1,061) |
| cgroup block writes per msg | 85,281 (79,309 to 85,961) | 3,698 (3,125 to 4,300) | 307 (185 to 330) |
| Device flushes (whole disk) | 3,537 (3,484 to 3,542) | 138 (129 to 156) | 38 (18 to 40) |
| Bench client CPU (s) | 1.00 (0.83 to 1.18) | 1.01 (1.00 to 1.02) | 0.81 (0.80 to 0.86) |

### mixed-burst: publish+consume

10000 mixed messages, bodies averaging 398 B, 2 publisher(s) x 256 unconfirmed, 4 consumers

| Metric | arteria | arteria-interval | kafka |
| --- | ---: | ---: | ---: |
| Published msg/s | 76,052 (61,309 to 84,542) | 165,933 (161,052 to 168,442) | 31,566 (31,390 to 43,417) |
| Confirm latency p50 (ms) | 2.75 (2.38 to 2.94) | 1.43 (1.38 to 1.45) | 5.47 (5.43 to 5.49) |
| Confirm latency p99 (ms) | 13.57 (4.33 to 60.84) | 1.79 (1.78 to 2.61) | 101.29 (7.02 to 101.34) |
| Confirm latency p99.9 (ms) | 14.65 (4.38 to 60.88) | 1.88 (1.82 to 2.82) | 101.75 (7.24 to 102.21) |
| Consumed msg/s | 76,052 (61,148 to 84,182) | 165,006 (159,449 to 167,557) | 31,562 (31,385 to 43,407) |
| Wall time (s) | 0.13 (0.12 to 0.16) | 0.06 (0.06 to 0.06) | 0.32 (0.23 to 0.32) |
| Broker CPU (s) | 0.09 (0.07 to 0.09) | 0.06 (0.06 to 0.07) | 0.14 (0.12 to 0.14) |
| Broker CPU, average cores | 0.58 (0.55 to 0.68) | 1.00 (0.98 to 1.11) | 0.44 (0.38 to 0.61) |
| Broker CPU-s per 100k msgs | 0.90 (0.70 to 0.90) | 0.60 (0.60 to 0.70) | 1.40 (1.20 to 1.40) |
| RSS before (MiB) | 9.3 (9.1 to 9.4) | 9.4 (9.3 to 9.5) | 529.2 (528.5 to 530.7) |
| RSS peak (MiB) | 11.1 (10.9 to 11.1) | 11.1 (11.0 to 11.1) | 552.6 (552.3 to 553.6) |
| RSS at end (MiB) | 11.1 (10.9 to 11.1) | 11.1 (11.0 to 11.1) | 552.6 (552.3 to 553.6) |
| RSS after the settle pause (MiB) | 11.1 (10.9 to 11.1) | 11.1 (11.0 to 11.1) | 554.3 (552.5 to 555.6) |
| Broker read_bytes (MiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |
| Broker write_bytes per msg | 1,725 (1,219 to 1,846) | 713 (707 to 715) | 627 (624 to 627) |
| cgroup block writes per msg | 1,723 (1,240 to 1,877) | 50 (11 to 50) | 20 (16 to 20) |
| Device flushes (whole disk) | 88 (87 to 109) | 2 (1 to 2) | 3 (3 to 3) |
| Bench client CPU (s) | 0.49 (0.49 to 0.50) | 0.51 (0.50 to 0.53) | 0.22 (0.21 to 0.23) |

### mixed-backlog: publish+consume

10000 mixed messages, bodies averaging 398 B, 2 publisher(s) x 256 unconfirmed, 2 consumers

| Metric | arteria | arteria-interval | kafka |
| --- | ---: | ---: | ---: |
| Published msg/s | 92,952 (92,653 to 105,418) | 243,034 (233,814 to 317,677) | 31,766 (31,595 to 43,961) |
| Confirm latency p50 (ms) | 2.21 (2.19 to 2.40) | 0.82 (0.71 to 0.84) | 5.41 (5.40 to 5.46) |
| Confirm latency p99 (ms) | 4.36 (4.28 to 5.24) | 1.35 (1.32 to 5.70) | 101.16 (6.73 to 101.19) |
| Confirm latency p99.9 (ms) | 4.42 (4.29 to 5.31) | 5.88 (1.48 to 6.99) | 101.34 (6.89 to 102.10) |
| Consumed msg/s | 92,939 (92,662 to 105,427) | 241,439 (233,601 to 313,650) | 31,758 (31,601 to 43,935) |
| Wall time (s) | 0.11 (0.10 to 0.11) | 0.04 (0.03 to 0.04) | 0.32 (0.23 to 0.32) |
| Broker CPU (s) | 0.05 (0.05 to 0.06) | 0.04 (0.04 to 0.04) | 0.19 (0.10 to 0.19) |
| Broker CPU, average cores | 0.52 (0.46 to 0.56) | 0.95 (0.91 to 1.25) | 0.60 (0.44 to 0.60) |
| Broker CPU-s per 100k msgs | 0.50 (0.50 to 0.60) | 0.40 (0.40 to 0.40) | 1.90 (1.00 to 1.90) |
| RSS before (MiB) | 10.9 (10.8 to 11.1) | 11.0 (10.9 to 11.1) | 554.7 (554.5 to 556.0) |
| RSS peak (MiB) | 11.8 (11.8 to 12.2) | 12.0 (11.8 to 12.0) | 583.4 (575.6 to 585.0) |
| RSS at end (MiB) | 11.8 (11.8 to 12.2) | 12.0 (11.8 to 12.0) | 583.4 (575.6 to 585.0) |
| RSS after the settle pause (MiB) | 11.8 (11.8 to 12.2) | 12.0 (11.8 to 12.1) | 585.1 (578.0 to 585.8) |
| Broker read_bytes (MiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |
| Broker write_bytes per msg | 1,624 (1,493 to 1,842) | 686 (686 to 688) | 609 (607 to 613) |
| cgroup block writes per msg | 1,656 (1,516 to 1,862) | 11 (11 to 14) | 0 (0 to 4) |
| Device flushes (whole disk) | 94 (84 to 102) | 1 (1 to 1) | 0 (0 to 1) |
| Bench client CPU (s) | 0.30 (0.29 to 0.34) | 0.29 (0.28 to 0.31) | 0.19 (0.17 to 0.19) |

### mixed-backlog: drain

5000 mixed messages, bodies averaging 398 B, 4 consumers draining the backlog

| Metric | arteria | arteria-interval | kafka |
| --- | ---: | ---: | ---: |
| Consumed msg/s | 209,467 (202,156 to 210,771) | 229,271 (199,950 to 234,641) | 81,547 (46,179 to 85,903) |
| Wall time (s) | 0.03 (0.02 to 0.03) | 0.02 (0.02 to 0.03) | 0.06 (0.06 to 0.11) |
| Broker CPU (s) | 0.02 (0.02 to 0.03) | 0.02 (0.02 to 0.03) | 0.03 (0.03 to 0.04) |
| Broker CPU, average cores | 0.83 (0.80 to 1.20) | 0.91 (0.91 to 1.15) | 0.51 (0.28 to 0.65) |
| Broker CPU-s per 100k msgs | 0.40 (0.40 to 0.60) | 0.40 (0.40 to 0.60) | 0.60 (0.60 to 0.80) |
| RSS before (MiB) | 11.8 (11.5 to 11.8) | 12.0 (11.8 to 12.1) | 576.7 (576.1 to 577.6) |
| RSS peak (MiB) | 12.8 (12.8 to 12.9) | 13.1 (12.9 to 13.3) | 577.7 (576.8 to 578.2) |
| RSS at end (MiB) | 12.8 (12.8 to 12.9) | 13.1 (12.9 to 13.3) | 577.7 (576.8 to 578.2) |
| RSS after the settle pause (MiB) | 12.8 (12.8 to 12.9) | 13.1 (12.9 to 13.3) | 578.9 (578.8 to 579.8) |
| Broker read_bytes (MiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |
| Broker write_bytes per msg | 34 (33 to 39) | 39 (34 to 48) | 1 (1 to 1) |
| cgroup block writes per msg | 0 (0 to 0) | 0 (0 to 16) | 0 (0 to 0) |
| Device flushes (whole disk) | 0 (0 to 0) | 0 (0 to 1) | 0 (0 to 0) |
| Bench client CPU (s) | 0.14 (0.13 to 0.14) | 0.12 (0.12 to 0.15) | 0.02 (0.02 to 0.02) |

### idle-after: idle 2 s

| Metric | arteria | arteria-interval | kafka |
| --- | ---: | ---: | ---: |
| Broker CPU, average cores | 0.0000 (0.0000 to 0.0000) | 0.0000 (0.0000 to 0.0000) | 0.0150 (0.0100 to 0.0150) |
| RSS (MiB) | 12.8 (12.8 to 12.9) | 13.1 (12.9 to 13.3) | 579.0 (578.8 to 579.9) |
| Threads | 5 (5 to 8) | 9 (8 to 9) | 112 (112 to 112) |
| Broker write_bytes (KiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) | 272.0 (144.0 to 272.0) |

### idle-restarted: idle 2 s

| Metric | arteria | arteria-interval | kafka |
| --- | ---: | ---: | ---: |
| Broker CPU, average cores | 0.0000 (0.0000 to 0.0000) | 0.0000 (0.0000 to 0.0000) | 0.0550 (0.0500 to 0.0550) |
| RSS (MiB) | 11.3 (11.2 to 11.3) | 11.2 (11.2 to 11.3) | 418.8 (416.9 to 419.0) |
| Threads | 3 (3 to 3) | 3 (3 to 3) | 111 (111 to 111) |
| Broker write_bytes (KiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) | 5,680.0 (5,328.0 to 6,684.0) |

