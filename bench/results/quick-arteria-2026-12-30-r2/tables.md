Each cell is the median of 3 runs, with the range in parentheses.

Broker limits: per broker/node cgroup: CPU 6 CPUs, memory 2048 MiB.

Cluster node data: a: /home/aldo/.cache/arteria-bench/data (/dev/nvme0n1p2[/@/home] btrfs); b: /media/Backup/podman-volume (/dev/sdb1 xfs); c: /media/Storage/arteria-bench (/dev/sdc1 ext4).

### Footprint

| Metric | arteria | arteria-interval | arteria-cluster |
| --- | ---: | ---: | ---: |
| Binary or image size (MB) | 4.4 (4.4 to 4.4) | 4.4 (4.4 to 4.4) | 4.4 (4.4 to 4.4) |
| Start to first accepted connection, empty data (ms) | 9 (7 to 15) | 9 (9 to 14) | 193 (183 to 367) |
| Broker-reported start time (ms) | n/a | n/a | n/a |
| Start on the data left by the runs (ms) | 30 (30 to 39) | 20 (19 to 30) | 164 (148 to 167) |
| Stop after the runs, SIGTERM to exit (ms) | 45 (36 to 47) | 9 (4 to 42) | 47 (23 to 50) |
| Data on disk after the runs, apparent (MiB) | 16.2 (16.2 to 16.2) | 16.2 (16.2 to 16.2) | 16.2 (16.2 to 16.2) |
| Data on disk after the runs, allocated (MiB) | 16.3 (16.3 to 16.3) | 16.3 (16.3 to 16.3) | 18.5 (18.5 to 21.5) |

Arteria binary started directly (no systemd-run), empty data dir, 5 times: median 4.6 ms, min 4.4, max 5.9; RSS at that moment 5.7 MiB.

### idle-start: idle 2 s

| Metric | arteria | arteria-interval | arteria-cluster |
| --- | ---: | ---: | ---: |
| Broker CPU, average cores | 0.0000 (0.0000 to 0.0000) | 0.0000 (0.0000 to 0.0000) | 0.0000 (0.0000 to 0.0000) |
| RSS (MiB) | 7.7 (7.5 to 7.8) | 7.6 (7.5 to 7.7) | 23.0 (23.0 to 23.2) |
| Threads | 3 (3 to 3) | 3 (3 to 3) | 9 (9 to 9) |
| Broker write_bytes (KiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |

### mixed-warmup: publish+consume

800 mixed messages, bodies averaging 397 B, 2 publisher(s) x 256 unconfirmed, 4 consumers

| Metric | arteria | arteria-interval | arteria-cluster |
| --- | ---: | ---: | ---: |
| Published msg/s | 44,365 (37,315 to 55,323) | 251,276 (250,877 to 264,464) | 237,394 (228,733 to 243,461) |
| Confirm latency p50 (ms) | 3.17 (3.13 to 3.81) | 0.60 (0.58 to 0.71) | 0.68 (0.53 to 0.79) |
| Confirm latency p99 (ms) | 5.07 (3.96 to 9.17) | 1.20 (1.10 to 1.45) | 1.59 (1.48 to 1.66) |
| Confirm latency p99.9 (ms) | 6.06 (4.11 to 9.17) | 1.21 (1.10 to 1.46) | 1.59 (1.48 to 1.66) |
| Consumed msg/s | 44,385 (37,233 to 55,351) | 248,652 (247,031 to 260,050) | 239,746 (226,134 to 245,626) |
| Wall time (s) | 0.02 (0.01 to 0.02) | 0.00 (0.00 to 0.00) | 0.00 (0.00 to 0.00) |
| Broker CPU (s) | 0.01 (0.00 to 0.01) | 0.00 (0.00 to 0.01) | 0.01 (0.00 to 0.02) |
| Broker CPU, average cores | 0.43 (0.00 to 0.56) | 0.00 (0.00 to 2.50) | 2.50 (0.00 to 5.00) |
| Broker CPU-s per 100k msgs | 1.25 (0.00 to 1.25) | 0.00 (0.00 to 1.25) | 1.25 (0.00 to 2.50) |
| RSS before (MiB) | 8.0 (7.9 to 8.1) | 7.9 (7.9 to 8.1) | 23.9 (23.8 to 23.9) |
| RSS peak (MiB) | 9.7 (9.6 to 9.9) | 9.3 (9.3 to 9.6) | 26.4 (26.1 to 26.5) |
| RSS at end (MiB) | 9.7 (9.6 to 9.9) | 9.3 (9.3 to 9.6) | 26.4 (26.1 to 26.5) |
| RSS after the settle pause (MiB) | 9.7 (9.6 to 9.9) | 9.5 (9.5 to 9.8) | 26.5 (26.3 to 26.5) |
| Broker read_bytes (MiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |
| Broker write_bytes per msg | 1,853 (1,736 to 2,099) | 891 (870 to 906) | 922 (876 to 1,004) |
| cgroup block writes per msg | 1,833 (1,720 to 2,068) | 184 (148 to 184) | 216 (140 to 298) |
| Device flushes (whole disk) | 10 (10 to 13) | 2 (1 to 2) | 6 (3 to 7) |
| Bench client CPU (s) | 0.03 (0.02 to 0.07) | 0.02 (0.02 to 0.03) | 0.03 (0.02 to 0.03) |

### mixed-steady: publish+consume

3500 mixed messages, bodies averaging 413 B, 2 publisher(s) x 256 unconfirmed, 4 consumers

| Metric | arteria | arteria-interval | arteria-cluster |
| --- | ---: | ---: | ---: |
| Published msg/s | 500 (500 to 500) | 500 (500 to 500) | 500 (500 to 500) |
| Confirm latency p50 (ms) | 1.05 (1.05 to 3.88) | 0.04 (0.04 to 0.04) | 0.06 (0.06 to 0.06) |
| Confirm latency p99 (ms) | 8.90 (1.85 to 10.07) | 0.12 (0.10 to 0.12) | 302.29 (243.31 to 339.00) |
| Confirm latency p99.9 (ms) | 13.36 (12.04 to 75.30) | 0.17 (0.16 to 0.18) | 368.64 (318.21 to 443.21) |
| Consumed msg/s | 500 (500 to 500) | 500 (500 to 500) | 500 (500 to 500) |
| Wall time (s) | 7.00 (7.00 to 7.00) | 7.00 (7.00 to 7.00) | 7.00 (7.00 to 7.00) |
| Broker CPU (s) | 0.36 (0.34 to 0.39) | 0.33 (0.30 to 0.33) | 0.34 (0.32 to 0.35) |
| Broker CPU, average cores | 0.05 (0.05 to 0.06) | 0.05 (0.04 to 0.05) | 0.05 (0.05 to 0.05) |
| Broker CPU-s per 100k msgs | 10.29 (9.71 to 11.14) | 9.43 (8.57 to 9.43) | 9.71 (9.14 to 10.00) |
| RSS before (MiB) | 9.6 (9.5 to 9.7) | 9.5 (9.5 to 9.5) | 26.3 (26.0 to 26.3) |
| RSS peak (MiB) | 11.6 (11.5 to 11.6) | 11.8 (11.7 to 12.0) | 28.6 (28.5 to 28.8) |
| RSS at end (MiB) | 11.6 (11.5 to 11.6) | 11.8 (11.7 to 12.0) | 28.6 (28.5 to 28.8) |
| RSS after the settle pause (MiB) | 11.6 (11.5 to 11.6) | 11.8 (11.7 to 12.0) | 28.6 (28.5 to 28.8) |
| Broker read_bytes (MiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |
| Broker write_bytes per msg | 71,579 (54,081 to 71,905) | 6,064 (5,960 to 7,597) | 4,384 (3,647 to 4,593) |
| cgroup block writes per msg | 75,611 (56,671 to 75,877) | 6,080 (5,958 to 7,629) | 4,886 (4,140 to 5,109) |
| Device flushes (whole disk) | 3,507 (2,329 to 3,550) | 143 (135 to 147) | 791 (789 to 791) |
| Bench client CPU (s) | 0.85 (0.84 to 1.22) | 0.96 (0.94 to 0.98) | 0.99 (0.98 to 1.05) |

### mixed-burst: publish+consume

10000 mixed messages, bodies averaging 398 B, 2 publisher(s) x 256 unconfirmed, 4 consumers

| Metric | arteria | arteria-interval | arteria-cluster |
| --- | ---: | ---: | ---: |
| Published msg/s | 93,610 (81,723 to 97,852) | 404,915 (341,624 to 406,640) | 419,584 (389,991 to 441,400) |
| Confirm latency p50 (ms) | 2.40 (2.39 to 2.50) | 0.54 (0.53 to 0.61) | 0.47 (0.43 to 0.47) |
| Confirm latency p99 (ms) | 3.80 (3.43 to 9.30) | 1.83 (1.01 to 1.94) | 1.88 (1.53 to 1.95) |
| Confirm latency p99.9 (ms) | 5.39 (3.87 to 11.37) | 2.02 (1.35 to 2.52) | 1.93 (1.56 to 1.99) |
| Consumed msg/s | 93,619 (81,733 to 97,859) | 404,268 (340,973 to 405,608) | 419,773 (390,437 to 438,731) |
| Wall time (s) | 0.11 (0.10 to 0.12) | 0.03 (0.03 to 0.03) | 0.02 (0.02 to 0.03) |
| Broker CPU (s) | 0.08 (0.08 to 0.09) | 0.02 (0.02 to 0.03) | 0.07 (0.06 to 0.08) |
| Broker CPU, average cores | 0.75 (0.65 to 0.88) | 0.80 (0.80 to 1.00) | 3.04 (2.31 to 3.33) |
| Broker CPU-s per 100k msgs | 0.80 (0.80 to 0.90) | 0.20 (0.20 to 0.30) | 0.70 (0.60 to 0.80) |
| RSS before (MiB) | 11.6 (11.5 to 11.6) | 11.8 (11.7 to 12.0) | 28.6 (28.5 to 28.8) |
| RSS peak (MiB) | 13.9 (13.9 to 14.0) | 13.9 (13.8 to 14.1) | 30.5 (30.4 to 30.8) |
| RSS at end (MiB) | 13.9 (13.9 to 14.0) | 13.9 (13.8 to 14.1) | 30.5 (30.4 to 30.8) |
| RSS after the settle pause (MiB) | 13.9 (13.9 to 14.0) | 13.9 (13.8 to 14.1) | 30.5 (30.4 to 30.8) |
| Broker read_bytes (MiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |
| Broker write_bytes per msg | 1,951 (1,719 to 1,999) | 711 (709 to 713) | 713 (709 to 716) |
| cgroup block writes per msg | 1,985 (1,753 to 2,000) | 10 (10 to 13) | 11 (7 to 16) |
| Device flushes (whole disk) | 89 (81 to 95) | 1 (1 to 2) | 5 (5 to 5) |
| Bench client CPU (s) | 0.30 (0.27 to 0.31) | 0.27 (0.24 to 0.31) | 0.32 (0.30 to 0.34) |

### mixed-backlog: publish+consume

10000 mixed messages, bodies averaging 398 B, 2 publisher(s) x 256 unconfirmed, 2 consumers

| Metric | arteria | arteria-interval | arteria-cluster |
| --- | ---: | ---: | ---: |
| Published msg/s | 92,742 (88,022 to 103,831) | 437,079 (343,810 to 518,644) | 415,981 (345,306 to 428,832) |
| Confirm latency p50 (ms) | 2.40 (2.32 to 2.52) | 0.39 (0.36 to 0.40) | 0.42 (0.41 to 0.47) |
| Confirm latency p99 (ms) | 3.83 (2.98 to 11.39) | 5.45 (1.38 to 10.77) | 4.21 (1.13 to 8.87) |
| Confirm latency p99.9 (ms) | 3.88 (3.03 to 13.69) | 5.63 (1.49 to 10.87) | 4.40 (1.70 to 8.97) |
| Consumed msg/s | 92,750 (88,032 to 104,948) | 436,784 (343,628 to 518,655) | 415,218 (345,143 to 430,721) |
| Wall time (s) | 0.11 (0.10 to 0.11) | 0.02 (0.02 to 0.03) | 0.03 (0.02 to 0.03) |
| Broker CPU (s) | 0.07 (0.06 to 0.08) | 0.02 (0.02 to 0.02) | 0.07 (0.06 to 0.08) |
| Broker CPU, average cores | 0.73 (0.53 to 0.74) | 0.83 (0.67 to 1.00) | 2.40 (2.33 to 3.33) |
| Broker CPU-s per 100k msgs | 0.70 (0.60 to 0.80) | 0.20 (0.20 to 0.20) | 0.70 (0.60 to 0.80) |
| RSS before (MiB) | 13.9 (13.9 to 14.0) | 13.8 (13.8 to 13.9) | 30.5 (30.4 to 30.8) |
| RSS peak (MiB) | 15.0 (14.9 to 15.5) | 14.9 (14.8 to 15.4) | 32.6 (32.5 to 32.8) |
| RSS at end (MiB) | 15.0 (14.9 to 15.5) | 14.9 (14.8 to 15.4) | 32.6 (32.5 to 32.8) |
| RSS after the settle pause (MiB) | 15.0 (14.9 to 15.5) | 14.9 (14.9 to 15.5) | 32.7 (32.5 to 32.8) |
| Broker read_bytes (MiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |
| Broker write_bytes per msg | 2,083 (1,911 to 2,267) | 689 (685 to 692) | 692 (689 to 695) |
| cgroup block writes per msg | 2,109 (1,925 to 2,301) | 14 (6 to 14) | 13 (10 to 16) |
| Device flushes (whole disk) | 86 (80 to 87) | 1 (1 to 1) | 7 (6 to 7) |
| Bench client CPU (s) | 0.21 (0.20 to 0.21) | 0.21 (0.20 to 0.23) | 0.25 (0.24 to 0.26) |

### mixed-backlog: drain

5000 mixed messages, bodies averaging 398 B, 4 consumers draining the backlog

| Metric | arteria | arteria-interval | arteria-cluster |
| --- | ---: | ---: | ---: |
| Consumed msg/s | 569,096 (563,852 to 571,161) | 548,232 (487,818 to 737,213) | 502,124 (492,699 to 595,643) |
| Wall time (s) | 0.01 (0.01 to 0.01) | 0.01 (0.01 to 0.01) | 0.01 (0.01 to 0.01) |
| Broker CPU (s) | 0.01 (0.00 to 0.01) | 0.01 (0.01 to 0.01) | 0.03 (0.00 to 0.03) |
| Broker CPU, average cores | 1.11 (0.00 to 1.11) | 1.00 (0.91 to 1.43) | 2.73 (0.00 to 3.00) |
| Broker CPU-s per 100k msgs | 0.20 (0.00 to 0.20) | 0.20 (0.20 to 0.20) | 0.60 (0.00 to 0.60) |
| RSS before (MiB) | 15.0 (14.9 to 15.5) | 14.9 (14.9 to 15.5) | 32.7 (32.6 to 32.9) |
| RSS peak (MiB) | 16.7 (16.7 to 16.8) | 16.6 (16.6 to 16.7) | 33.8 (33.2 to 34.0) |
| RSS at end (MiB) | 16.7 (16.7 to 16.8) | 16.6 (16.6 to 16.7) | 33.8 (33.2 to 34.0) |
| RSS after the settle pause (MiB) | 16.7 (16.7 to 16.8) | 16.6 (16.6 to 16.7) | 33.8 (33.2 to 34.0) |
| Broker read_bytes (MiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |
| Broker write_bytes per msg | 38 (34 to 38) | 34 (34 to 37) | 39 (39 to 39) |
| cgroup block writes per msg | 0 (0 to 0) | 0 (0 to 0) | 0 (0 to 0) |
| Device flushes (whole disk) | 0 (0 to 0) | 0 (0 to 0) | 0 (0 to 0) |
| Bench client CPU (s) | 0.10 (0.09 to 0.10) | 0.10 (0.09 to 0.10) | 0.12 (0.10 to 0.12) |

### idle-after: idle 2 s

| Metric | arteria | arteria-interval | arteria-cluster |
| --- | ---: | ---: | ---: |
| Broker CPU, average cores | 0.0000 (0.0000 to 0.0000) | 0.0000 (0.0000 to 0.0000) | 0.0000 (0.0000 to 0.0050) |
| RSS (MiB) | 16.0 (15.7 to 16.7) | 15.8 (15.4 to 15.8) | 33.7 (33.0 to 33.8) |
| Threads | 14 (14 to 19) | 27 (27 to 27) | 37 (36 to 38) |
| Broker write_bytes (KiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |

### idle-restarted: idle 2 s

| Metric | arteria | arteria-interval | arteria-cluster |
| --- | ---: | ---: | ---: |
| Broker CPU, average cores | 0.0000 (0.0000 to 0.0050) | 0.0000 (0.0000 to 0.0000) | 0.0000 (0.0000 to 0.0000) |
| RSS (MiB) | 12.7 (12.5 to 12.7) | 12.6 (12.6 to 12.6) | 31.1 (30.6 to 31.4) |
| Threads | 3 (3 to 3) | 3 (3 to 3) | 9 (9 to 9) |
| Broker write_bytes (KiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |

