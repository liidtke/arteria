Each cell is the median of 3 runs, with the range in parentheses.

Broker limits: per broker/node cgroup: CPU 6 CPUs, memory 2048 MiB.

Cluster node data: a: /home/aldo/.cache/arteria-bench/data (/dev/nvme0n1p2[/@/home] btrfs); b: /media/Backup/podman-volume (/dev/sdb1 xfs); c: /media/Storage/arteria-bench (/dev/sdc1 ext4).

### Footprint

| Metric | arteria | arteria-interval | arteria-cluster |
| --- | ---: | ---: | ---: |
| Binary or image size (MB) | 4.4 (4.4 to 4.4) | 4.4 (4.4 to 4.4) | 4.4 (4.4 to 4.4) |
| Start to first accepted connection, empty data (ms) | 9 (9 to 15) | 9 (7 to 13) | 194 (154 to 198) |
| Broker-reported start time (ms) | n/a | n/a | n/a |
| Start on the data left by the runs (ms) | 30 (26 to 33) | 22 (20 to 32) | 153 (145 to 159) |
| Stop after the runs, SIGTERM to exit (ms) | 46 (46 to 50) | 30 (3 to 42) | 12 (2 to 31) |
| Data on disk after the runs, apparent (MiB) | 16.2 (16.2 to 16.2) | 16.2 (16.2 to 16.2) | 16.2 (16.2 to 16.2) |
| Data on disk after the runs, allocated (MiB) | 16.3 (16.3 to 16.3) | 16.3 (16.3 to 16.3) | 18.6 (18.1 to 20.4) |

Arteria binary started directly (no systemd-run), empty data dir, 5 times: median 3.9 ms, min 2.4, max 4.6; RSS at that moment 5.6 MiB.

### idle-start: idle 2 s

| Metric | arteria | arteria-interval | arteria-cluster |
| --- | ---: | ---: | ---: |
| Broker CPU, average cores | 0.0000 (0.0000 to 0.0000) | 0.0000 (0.0000 to 0.0000) | 0.0000 (0.0000 to 0.0000) |
| RSS (MiB) | 7.8 (7.7 to 7.8) | 7.8 (7.5 to 7.8) | 23.2 (23.2 to 23.4) |
| Threads | 3 (3 to 3) | 3 (3 to 3) | 9 (9 to 9) |
| Broker write_bytes (KiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |

### mixed-warmup: publish+consume

800 mixed messages, bodies averaging 397 B, 2 publisher(s) x 256 unconfirmed, 4 consumers

| Metric | arteria | arteria-interval | arteria-cluster |
| --- | ---: | ---: | ---: |
| Published msg/s | 31,842 (28,197 to 32,951) | 178,341 (102,618 to 191,828) | 227,970 (107,773 to 232,066) |
| Confirm latency p50 (ms) | 5.89 (3.79 to 8.12) | 1.00 (0.88 to 1.03) | 0.78 (0.61 to 0.84) |
| Confirm latency p99 (ms) | 8.25 (6.69 to 9.72) | 2.05 (1.98 to 5.64) | 1.69 (1.41 to 4.68) |
| Confirm latency p99.9 (ms) | 8.27 (6.71 to 9.72) | 2.06 (1.98 to 6.21) | 1.69 (1.60 to 4.69) |
| Consumed msg/s | 31,845 (28,194 to 33,017) | 177,343 (101,851 to 190,031) | 225,591 (107,804 to 234,066) |
| Wall time (s) | 0.03 (0.03 to 0.03) | 0.01 (0.00 to 0.01) | 0.00 (0.00 to 0.01) |
| Broker CPU (s) | 0.01 (0.01 to 0.01) | 0.00 (0.00 to 0.01) | 0.01 (0.00 to 0.01) |
| Broker CPU, average cores | 0.37 (0.34 to 0.40) | 0.00 (0.00 to 2.00) | 1.25 (0.00 to 2.50) |
| Broker CPU-s per 100k msgs | 1.25 (1.25 to 1.25) | 0.00 (0.00 to 1.25) | 1.25 (0.00 to 1.25) |
| RSS before (MiB) | 8.0 (8.0 to 8.1) | 8.0 (7.9 to 8.0) | 24.0 (23.9 to 24.0) |
| RSS peak (MiB) | 10.0 (10.0 to 10.1) | 9.7 (9.6 to 10.0) | 26.3 (26.2 to 26.4) |
| RSS at end (MiB) | 10.0 (10.0 to 10.1) | 9.7 (9.6 to 10.0) | 26.3 (26.2 to 26.4) |
| RSS after the settle pause (MiB) | 10.0 (10.0 to 10.1) | 9.7 (9.6 to 10.0) | 26.5 (26.4 to 26.6) |
| Broker read_bytes (MiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |
| Broker write_bytes per msg | 2,918 (2,207 to 3,538) | 1,091 (860 to 1,162) | 845 (824 to 850) |
| cgroup block writes per msg | 2,949 (2,227 to 3,497) | 420 (108 to 568) | 113 (97 to 123) |
| Device flushes (whole disk) | 20 (13 to 26) | 3 (1 to 3) | 3 (2 to 4) |
| Bench client CPU (s) | 0.02 (0.02 to 0.06) | 0.03 (0.02 to 0.04) | 0.04 (0.03 to 0.05) |

### mixed-steady: publish+consume

3500 mixed messages, bodies averaging 413 B, 2 publisher(s) x 256 unconfirmed, 4 consumers

| Metric | arteria | arteria-interval | arteria-cluster |
| --- | ---: | ---: | ---: |
| Published msg/s | 500 (500 to 500) | 500 (500 to 500) | 500 (500 to 500) |
| Confirm latency p50 (ms) | 1.05 (1.04 to 1.05) | 0.04 (0.04 to 0.04) | 0.06 (0.06 to 0.06) |
| Confirm latency p99 (ms) | 1.69 (1.62 to 15.50) | 0.11 (0.11 to 0.12) | 115.01 (77.95 to 128.88) |
| Confirm latency p99.9 (ms) | 4.85 (4.76 to 79.36) | 0.40 (0.34 to 0.42) | 195.09 (175.22 to 198.87) |
| Consumed msg/s | 500 (500 to 500) | 500 (500 to 500) | 500 (500 to 500) |
| Wall time (s) | 7.00 (7.00 to 7.00) | 7.00 (7.00 to 7.00) | 7.00 (7.00 to 7.00) |
| Broker CPU (s) | 0.35 (0.34 to 0.35) | 0.24 (0.22 to 0.26) | 0.32 (0.31 to 0.34) |
| Broker CPU, average cores | 0.05 (0.05 to 0.05) | 0.03 (0.03 to 0.04) | 0.05 (0.04 to 0.05) |
| Broker CPU-s per 100k msgs | 10.00 (9.71 to 10.00) | 6.86 (6.29 to 7.43) | 9.14 (8.86 to 9.71) |
| RSS before (MiB) | 9.8 (9.8 to 10.0) | 9.7 (9.6 to 9.7) | 26.5 (26.4 to 26.6) |
| RSS peak (MiB) | 11.6 (11.5 to 11.7) | 11.4 (11.4 to 11.5) | 28.5 (28.5 to 28.7) |
| RSS at end (MiB) | 11.6 (11.5 to 11.7) | 11.4 (11.4 to 11.5) | 28.5 (28.5 to 28.7) |
| RSS after the settle pause (MiB) | 11.6 (11.5 to 11.7) | 11.4 (11.4 to 11.5) | 28.5 (28.5 to 28.7) |
| Broker read_bytes (MiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.1) |
| Broker write_bytes per msg | 73,105 (72,978 to 73,895) | 14,013 (12,136 to 15,032) | 5,021 (4,195 to 5,193) |
| cgroup block writes per msg | 77,184 (76,954 to 77,907) | 14,302 (12,439 to 15,324) | 5,522 (4,679 to 5,740) |
| Device flushes (whole disk) | 3,536 (3,505 to 3,555) | 382 (377 to 388) | 890 (882 to 910) |
| Bench client CPU (s) | 0.90 (0.89 to 1.24) | 0.99 (0.96 to 0.99) | 1.04 (1.03 to 1.05) |

### mixed-burst: publish+consume

10000 mixed messages, bodies averaging 398 B, 2 publisher(s) x 256 unconfirmed, 4 consumers

| Metric | arteria | arteria-interval | arteria-cluster |
| --- | ---: | ---: | ---: |
| Published msg/s | 49,872 (46,920 to 53,866) | 344,522 (342,557 to 358,640) | 382,916 (335,307 to 433,895) |
| Confirm latency p50 (ms) | 4.68 (4.63 to 4.93) | 0.60 (0.59 to 0.63) | 0.49 (0.46 to 0.54) |
| Confirm latency p99 (ms) | 10.32 (6.59 to 11.42) | 1.72 (1.65 to 2.56) | 1.50 (1.42 to 6.70) |
| Confirm latency p99.9 (ms) | 10.41 (8.09 to 13.11) | 1.93 (1.71 to 2.66) | 1.66 (1.48 to 7.07) |
| Consumed msg/s | 49,872 (46,922 to 53,866) | 343,809 (342,140 to 358,974) | 382,601 (335,086 to 432,891) |
| Wall time (s) | 0.20 (0.19 to 0.21) | 0.03 (0.03 to 0.03) | 0.03 (0.02 to 0.03) |
| Broker CPU (s) | 0.10 (0.09 to 0.11) | 0.03 (0.02 to 0.03) | 0.07 (0.06 to 0.07) |
| Broker CPU, average cores | 0.50 (0.48 to 0.52) | 1.00 (0.71 to 1.03) | 2.50 (2.33 to 2.59) |
| Broker CPU-s per 100k msgs | 1.00 (0.90 to 1.10) | 0.30 (0.20 to 0.30) | 0.70 (0.60 to 0.70) |
| RSS before (MiB) | 11.6 (11.5 to 11.7) | 11.4 (11.4 to 11.5) | 28.5 (28.5 to 28.7) |
| RSS peak (MiB) | 13.9 (13.7 to 14.0) | 13.6 (13.4 to 13.9) | 30.4 (30.3 to 30.8) |
| RSS at end (MiB) | 13.9 (13.7 to 14.0) | 13.6 (13.4 to 13.9) | 30.4 (30.3 to 30.8) |
| RSS after the settle pause (MiB) | 13.9 (13.7 to 14.0) | 13.6 (13.4 to 13.9) | 30.4 (30.3 to 30.8) |
| Broker read_bytes (MiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |
| Broker write_bytes per msg | 3,315 (3,016 to 3,793) | 727 (727 to 731) | 712 (711 to 715) |
| cgroup block writes per msg | 3,367 (3,061 to 3,860) | 40 (35 to 65) | 11 (11 to 15) |
| Device flushes (whole disk) | 170 (152 to 171) | 2 (2 to 2) | 5 (5 to 6) |
| Bench client CPU (s) | 0.31 (0.29 to 0.35) | 0.27 (0.27 to 0.28) | 0.33 (0.32 to 0.36) |

### mixed-backlog: publish+consume

10000 mixed messages, bodies averaging 398 B, 2 publisher(s) x 256 unconfirmed, 2 consumers

| Metric | arteria | arteria-interval | arteria-cluster |
| --- | ---: | ---: | ---: |
| Published msg/s | 55,253 (49,448 to 67,588) | 480,068 (475,166 to 504,012) | 393,188 (360,704 to 436,042) |
| Confirm latency p50 (ms) | 4.45 (3.56 to 5.03) | 0.43 (0.41 to 0.44) | 0.43 (0.42 to 0.44) |
| Confirm latency p99 (ms) | 6.08 (4.53 to 6.69) | 1.13 (1.10 to 1.30) | 5.16 (2.11 to 6.37) |
| Confirm latency p99.9 (ms) | 6.13 (4.57 to 6.73) | 1.24 (1.14 to 1.30) | 5.58 (2.20 to 6.81) |
| Consumed msg/s | 55,254 (49,450 to 67,587) | 480,791 (475,907 to 503,155) | 393,766 (360,959 to 436,269) |
| Wall time (s) | 0.18 (0.15 to 0.20) | 0.02 (0.02 to 0.02) | 0.03 (0.02 to 0.03) |
| Broker CPU (s) | 0.09 (0.08 to 0.11) | 0.02 (0.01 to 0.02) | 0.06 (0.05 to 0.06) |
| Broker CPU, average cores | 0.54 (0.49 to 0.54) | 0.95 (0.48 to 1.00) | 2.14 (1.92 to 2.61) |
| Broker CPU-s per 100k msgs | 0.90 (0.80 to 1.10) | 0.20 (0.10 to 0.20) | 0.60 (0.50 to 0.60) |
| RSS before (MiB) | 13.7 (13.6 to 14.0) | 13.6 (13.4 to 13.7) | 30.4 (30.3 to 30.5) |
| RSS peak (MiB) | 14.7 (14.6 to 15.0) | 14.7 (14.5 to 14.9) | 32.6 (32.4 to 32.7) |
| RSS at end (MiB) | 14.7 (14.6 to 15.0) | 14.7 (14.5 to 14.9) | 32.6 (32.4 to 32.7) |
| RSS after the settle pause (MiB) | 14.7 (14.6 to 15.0) | 14.7 (14.5 to 14.9) | 32.6 (32.4 to 32.7) |
| Broker read_bytes (MiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |
| Broker write_bytes per msg | 2,925 (2,467 to 4,197) | 714 (712 to 718) | 701 (693 to 701) |
| cgroup block writes per msg | 2,956 (2,514 to 4,253) | 48 (48 to 52) | 21 (15 to 24) |
| Device flushes (whole disk) | 160 (122 to 160) | 2 (2 to 3) | 8 (7 to 8) |
| Bench client CPU (s) | 0.22 (0.20 to 0.25) | 0.21 (0.19 to 0.22) | 0.25 (0.22 to 0.25) |

### mixed-backlog: drain

5000 mixed messages, bodies averaging 398 B, 4 consumers draining the backlog

| Metric | arteria | arteria-interval | arteria-cluster |
| --- | ---: | ---: | ---: |
| Consumed msg/s | 520,797 (475,340 to 558,293) | 592,859 (534,492 to 632,647) | 569,341 (554,813 to 604,131) |
| Wall time (s) | 0.01 (0.01 to 0.01) | 0.01 (0.01 to 0.01) | 0.01 (0.01 to 0.01) |
| Broker CPU (s) | 0.01 (0.01 to 0.02) | 0.01 (0.01 to 0.02) | 0.02 (0.01 to 0.03) |
| Broker CPU, average cores | 1.00 (0.83 to 2.22) | 1.25 (1.11 to 2.50) | 2.22 (1.11 to 3.33) |
| Broker CPU-s per 100k msgs | 0.20 (0.20 to 0.40) | 0.20 (0.20 to 0.40) | 0.40 (0.20 to 0.60) |
| RSS before (MiB) | 14.7 (14.6 to 15.0) | 14.7 (14.5 to 14.9) | 32.4 (32.4 to 32.7) |
| RSS peak (MiB) | 16.6 (16.4 to 16.7) | 16.2 (16.1 to 16.9) | 33.2 (33.1 to 33.4) |
| RSS at end (MiB) | 16.6 (16.4 to 16.7) | 16.2 (16.1 to 16.9) | 33.2 (33.1 to 33.4) |
| RSS after the settle pause (MiB) | 16.6 (16.4 to 16.7) | 16.2 (16.1 to 16.9) | 33.2 (33.1 to 33.4) |
| Broker read_bytes (MiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |
| Broker write_bytes per msg | 37 (37 to 39) | 39 (34 to 50) | 39 (39 to 40) |
| cgroup block writes per msg | 0 (0 to 0) | 0 (0 to 15) | 0 (0 to 1) |
| Device flushes (whole disk) | 0 (0 to 0) | 0 (0 to 1) | 0 (0 to 0) |
| Bench client CPU (s) | 0.11 (0.10 to 0.11) | 0.09 (0.09 to 0.10) | 0.12 (0.11 to 0.12) |

### idle-after: idle 2 s

| Metric | arteria | arteria-interval | arteria-cluster |
| --- | ---: | ---: | ---: |
| Broker CPU, average cores | 0.0000 (0.0000 to 0.0000) | 0.0000 (0.0000 to 0.0000) | 0.0050 (0.0050 to 0.0050) |
| RSS (MiB) | 16.4 (15.6 to 16.7) | 15.7 (15.5 to 15.9) | 33.2 (32.8 to 33.2) |
| Threads | 9 (9 to 9) | 9 (9 to 9) | 27 (27 to 27) |
| Broker write_bytes (KiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |

### idle-restarted: idle 2 s

| Metric | arteria | arteria-interval | arteria-cluster |
| --- | ---: | ---: | ---: |
| Broker CPU, average cores | 0.0000 (0.0000 to 0.0000) | 0.0050 (0.0000 to 0.0050) | 0.0000 (0.0000 to 0.0050) |
| RSS (MiB) | 12.6 (12.4 to 12.6) | 12.4 (12.4 to 12.6) | 31.0 (30.8 to 31.3) |
| Threads | 3 (3 to 3) | 3 (3 to 3) | 9 (9 to 9) |
| Broker write_bytes (KiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |

