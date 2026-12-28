Each cell is the median of 3 runs, with the range in parentheses.

### Footprint

| Metric | arteria | arteria-interval | rabbitmq-classic |
| --- | ---: | ---: | ---: |
| Binary or image size (MB) | 3.1 (3.1 to 3.1) | 3.1 (3.1 to 3.1) | 256.6 (256.6 to 256.6) |
| Start to first accepted connection, empty data (ms) | 9 (9 to 19) | 17 (16 to 19) | 1,160 (1,089 to 1,232) |
| RabbitMQ's own reported start time (ms) | n/a | n/a | 1,105 (1,033 to 1,135) |
| Start on the data left by the runs (ms) | 24 (15 to 26) | 15 (15 to 32) | 1,644 (1,576 to 3,602) |
| Stop after the runs, SIGTERM to exit (ms) | 43 (8 to 46) | 8 (5 to 47) | 1,227 (1,209 to 1,542) |
| Data on disk after the runs, apparent (MiB) | 16.2 (16.2 to 16.2) | 16.2 (16.2 to 16.2) | 0.2 (0.2 to 0.2) |
| Data on disk after the runs, allocated (MiB) | 16.2 (16.2 to 16.2) | 16.2 (16.2 to 16.2) | 0.2 (0.2 to 0.2) |

Arteria binary started directly (no systemd-run), empty data dir, 5 times: median 3.8 ms, min 2.4, max 4.6; RSS at that moment 4.7 MiB.

### idle-start: idle 2 s

| Metric | arteria | arteria-interval | rabbitmq-classic |
| --- | ---: | ---: | ---: |
| Broker CPU, average cores | 0.0000 (0.0000 to 0.0000) | 0.0000 (0.0000 to 0.0000) | 0.0050 (0.0000 to 0.0050) |
| RSS (MiB) | 4.5 (4.5 to 4.7) | 4.5 (4.5 to 4.7) | 209.5 (204.7 to 222.3) |
| Threads | 1 (1 to 1) | 1 (1 to 1) | 69 (69 to 69) |
| Broker write_bytes (KiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) | 48.0 (48.0 to 80.0) |

### mixed-warmup: publish+consume

800 mixed messages, bodies averaging 397 B, 2 publisher(s) x 256 unconfirmed, 4 consumers

| Metric | arteria | arteria-interval | rabbitmq-classic |
| --- | ---: | ---: | ---: |
| Published msg/s | 51,374 (32,127 to 51,763) | 116,443 (67,665 to 122,667) | 75,336 (38,282 to 78,834) |
| Confirm latency p50 (ms) | 3.51 (3.48 to 4.33) | 1.40 (1.33 to 3.25) | 2.59 (2.31 to 2.90) |
| Confirm latency p99 (ms) | 6.61 (6.59 to 6.73) | 3.36 (3.18 to 6.15) | 4.06 (3.84 to 6.18) |
| Confirm latency p99.9 (ms) | 6.62 (6.59 to 7.16) | 3.36 (3.18 to 6.16) | 6.16 (4.06 to 6.21) |
| Consumed msg/s | 51,301 (32,069 to 51,735) | 116,270 (67,656 to 121,780) | 76,508 (38,715 to 80,398) |
| Wall time (s) | 0.02 (0.02 to 0.03) | 0.01 (0.01 to 0.01) | 0.01 (0.01 to 0.02) |
| Broker CPU (s) | 0.00 (0.00 to 0.00) | 0.00 (0.00 to 0.01) | 0.05 (0.04 to 0.06) |
| Broker CPU, average cores | 0.00 (0.00 to 0.00) | 0.00 (0.00 to 1.43) | 3.64 (2.73 to 4.55) |
| Broker CPU-s per 100k msgs | 0.00 (0.00 to 0.00) | 0.00 (0.00 to 1.25) | 6.25 (5.00 to 7.50) |
| RSS before (MiB) | 4.8 (4.8 to 5.0) | 4.9 (4.8 to 5.0) | 203.2 (197.1 to 212.6) |
| RSS peak (MiB) | 6.0 (5.9 to 6.3) | 5.9 (5.9 to 6.1) | 209.2 (204.7 to 217.9) |
| RSS at end (MiB) | 6.0 (5.9 to 6.3) | 5.9 (5.9 to 6.1) | 209.2 (204.7 to 217.9) |
| RSS after the settle pause (MiB) | 6.0 (5.9 to 6.3) | 5.9 (5.9 to 6.1) | 205.4 (200.4 to 214.7) |
| Broker read_bytes (MiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |
| Broker write_bytes per msg | 1,567 (1,516 to 1,659) | 819 (799 to 840) | 727 (671 to 742) |
| cgroup block writes per msg | 1,572 (1,516 to 1,659) | 128 (108 to 133) | 0 (0 to 0) |
| Device flushes (whole disk) | 9 (9 to 10) | 1 (1 to 2) | 0 (0 to 0) |
| Bench client CPU (s) | 0.03 (0.02 to 0.06) | 0.02 (0.02 to 0.04) | 0.05 (0.05 to 0.07) |

### mixed-steady: publish+consume

3500 mixed messages, bodies averaging 413 B, 2 publisher(s) x 256 unconfirmed, 4 consumers

| Metric | arteria | arteria-interval | rabbitmq-classic |
| --- | ---: | ---: | ---: |
| Published msg/s | 500 (500 to 500) | 500 (500 to 500) | 500 (500 to 500) |
| Confirm latency p50 (ms) | 1.05 (1.05 to 1.05) | 0.04 (0.04 to 0.04) | 0.18 (0.17 to 0.18) |
| Confirm latency p99 (ms) | 2.02 (1.66 to 2.08) | 1.07 (0.22 to 1.08) | 0.35 (0.31 to 0.66) |
| Confirm latency p99.9 (ms) | 4.85 (4.83 to 5.06) | 1.99 (1.25 to 1.99) | 0.77 (0.63 to 1.96) |
| Consumed msg/s | 500 (500 to 500) | 500 (500 to 500) | 500 (500 to 500) |
| Wall time (s) | 7.00 (7.00 to 7.00) | 7.00 (7.00 to 7.00) | 7.00 (7.00 to 7.00) |
| Broker CPU (s) | 0.32 (0.32 to 0.34) | 0.17 (0.17 to 0.18) | 0.94 (0.93 to 0.96) |
| Broker CPU, average cores | 0.05 (0.05 to 0.05) | 0.02 (0.02 to 0.03) | 0.13 (0.13 to 0.14) |
| Broker CPU-s per 100k msgs | 9.14 (9.14 to 9.71) | 4.86 (4.86 to 5.14) | 26.86 (26.57 to 27.43) |
| RSS before (MiB) | 6.0 (5.9 to 6.3) | 6.0 (5.9 to 6.1) | 202.6 (196.5 to 211.6) |
| RSS peak (MiB) | 6.8 (6.6 to 6.9) | 6.8 (6.8 to 6.9) | 202.9 (196.8 to 211.6) |
| RSS at end (MiB) | 6.8 (6.6 to 6.9) | 6.8 (6.8 to 6.9) | 181.1 (176.2 to 184.1) |
| RSS after the settle pause (MiB) | 6.8 (6.6 to 6.9) | 6.8 (6.8 to 6.9) | 180.8 (174.1 to 184.0) |
| Broker read_bytes (MiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |
| Broker write_bytes per msg | 77,756 (77,226 to 81,386) | 3,115 (2,896 to 3,526) | 15,642 (15,615 to 15,647) |
| cgroup block writes per msg | 81,890 (81,341 to 85,496) | 3,229 (3,005 to 3,627) | 13 (13 to 27) |
| Device flushes (whole disk) | 3,539 (3,533 to 3,549) | 114 (109 to 129) | 2 (1 to 29) |
| Bench client CPU (s) | 0.92 (0.88 to 1.16) | 0.98 (0.96 to 1.01) | 1.48 (1.45 to 1.50) |

### mixed-burst: publish+consume

10000 mixed messages, bodies averaging 398 B, 2 publisher(s) x 256 unconfirmed, 4 consumers

| Metric | arteria | arteria-interval | rabbitmq-classic |
| --- | ---: | ---: | ---: |
| Published msg/s | 60,486 (57,085 to 63,903) | 185,542 (180,255 to 187,163) | 101,801 (94,860 to 110,686) |
| Confirm latency p50 (ms) | 4.29 (3.72 to 4.38) | 1.28 (1.22 to 1.32) | 2.37 (2.08 to 2.38) |
| Confirm latency p99 (ms) | 7.35 (5.37 to 7.96) | 2.71 (2.56 to 2.94) | 4.64 (4.12 to 7.84) |
| Confirm latency p99.9 (ms) | 7.39 (5.76 to 8.01) | 2.74 (2.73 to 2.97) | 4.89 (4.41 to 11.13) |
| Consumed msg/s | 60,491 (57,086 to 63,870) | 185,509 (180,097 to 186,909) | 102,021 (95,119 to 111,101) |
| Wall time (s) | 0.17 (0.16 to 0.17) | 0.05 (0.05 to 0.06) | 0.10 (0.09 to 0.11) |
| Broker CPU (s) | 0.06 (0.06 to 0.06) | 0.05 (0.05 to 0.06) | 0.53 (0.46 to 0.55) |
| Broker CPU, average cores | 0.36 (0.34 to 0.38) | 0.93 (0.93 to 1.07) | 5.19 (5.05 to 5.35) |
| Broker CPU-s per 100k msgs | 0.60 (0.60 to 0.60) | 0.50 (0.50 to 0.60) | 5.30 (4.60 to 5.50) |
| RSS before (MiB) | 6.8 (6.7 to 6.9) | 6.8 (6.8 to 6.9) | 180.4 (170.1 to 183.4) |
| RSS peak (MiB) | 10.0 (9.9 to 10.1) | 10.1 (9.9 to 10.2) | 201.1 (190.7 to 202.9) |
| RSS at end (MiB) | 10.0 (9.9 to 10.1) | 10.1 (9.9 to 10.2) | 201.1 (190.7 to 202.9) |
| RSS after the settle pause (MiB) | 10.0 (9.9 to 10.1) | 10.1 (9.9 to 10.2) | 198.6 (187.4 to 200.4) |
| Broker read_bytes (MiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |
| Broker write_bytes per msg | 1,785 (1,734 to 1,792) | 713 (704 to 713) | 762 (750 to 766) |
| cgroup block writes per msg | 1,789 (1,746 to 1,810) | 52 (9 to 70) | 0 (0 to 0) |
| Device flushes (whole disk) | 101 (92 to 113) | 2 (1 to 2) | 0 (0 to 0) |
| Bench client CPU (s) | 0.31 (0.31 to 0.31) | 0.26 (0.19 to 0.28) | 0.52 (0.44 to 0.58) |

### mixed-backlog: publish+consume

10000 mixed messages, bodies averaging 398 B, 2 publisher(s) x 256 unconfirmed, 2 consumers

| Metric | arteria | arteria-interval | rabbitmq-classic |
| --- | ---: | ---: | ---: |
| Published msg/s | 63,008 (62,734 to 67,668) | 242,140 (233,149 to 242,458) | 105,202 (93,474 to 107,322) |
| Confirm latency p50 (ms) | 3.93 (3.53 to 4.01) | 0.95 (0.93 to 0.97) | 2.33 (2.26 to 2.51) |
| Confirm latency p99 (ms) | 5.25 (4.56 to 9.01) | 2.31 (2.15 to 2.59) | 3.81 (3.79 to 6.97) |
| Confirm latency p99.9 (ms) | 5.31 (4.63 to 9.68) | 2.44 (2.36 to 3.01) | 4.29 (4.00 to 8.41) |
| Consumed msg/s | 63,000 (62,734 to 67,670) | 242,160 (233,217 to 242,471) | 105,421 (93,688 to 107,648) |
| Wall time (s) | 0.16 (0.15 to 0.16) | 0.04 (0.04 to 0.04) | 0.10 (0.09 to 0.11) |
| Broker CPU (s) | 0.06 (0.05 to 0.06) | 0.04 (0.04 to 0.04) | 0.39 (0.39 to 0.40) |
| Broker CPU, average cores | 0.38 (0.31 to 0.40) | 0.95 (0.93 to 0.95) | 4.11 (3.70 to 4.19) |
| Broker CPU-s per 100k msgs | 0.60 (0.50 to 0.60) | 0.40 (0.40 to 0.40) | 3.90 (3.90 to 4.00) |
| RSS before (MiB) | 10.1 (9.9 to 10.1) | 10.1 (9.9 to 10.2) | 196.3 (184.7 to 198.3) |
| RSS peak (MiB) | 12.3 (12.0 to 12.4) | 12.4 (12.1 to 12.5) | 222.8 (209.4 to 223.5) |
| RSS at end (MiB) | 12.3 (12.0 to 12.4) | 12.4 (12.1 to 12.5) | 222.8 (209.4 to 223.5) |
| RSS after the settle pause (MiB) | 12.3 (12.0 to 12.4) | 12.4 (12.1 to 12.5) | 220.1 (206.6 to 220.2) |
| Broker read_bytes (MiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |
| Broker write_bytes per msg | 1,844 (1,740 to 1,862) | 686 (686 to 688) | 986 (919 to 988) |
| cgroup block writes per msg | 1,879 (1,772 to 1,895) | 11 (11 to 13) | 0 (0 to 0) |
| Device flushes (whole disk) | 103 (95 to 114) | 1 (1 to 1) | 0 (0 to 0) |
| Bench client CPU (s) | 0.24 (0.20 to 0.26) | 0.18 (0.16 to 0.18) | 0.36 (0.25 to 0.36) |

### mixed-backlog: drain

5000 mixed messages, bodies averaging 398 B, 4 consumers draining the backlog

| Metric | arteria | arteria-interval | rabbitmq-classic |
| --- | ---: | ---: | ---: |
| Consumed msg/s | 381,015 (374,313 to 391,190) | 380,750 (371,152 to 408,249) | 113,836 (109,329 to 114,932) |
| Wall time (s) | 0.01 (0.01 to 0.01) | 0.01 (0.01 to 0.01) | 0.04 (0.04 to 0.05) |
| Broker CPU (s) | 0.01 (0.01 to 0.02) | 0.01 (0.01 to 0.01) | 0.15 (0.13 to 0.15) |
| Broker CPU, average cores | 0.71 (0.71 to 1.33) | 0.77 (0.71 to 0.83) | 3.26 (2.89 to 3.41) |
| Broker CPU-s per 100k msgs | 0.20 (0.20 to 0.40) | 0.20 (0.20 to 0.20) | 3.00 (2.60 to 3.00) |
| RSS before (MiB) | 12.3 (12.0 to 12.4) | 12.4 (12.1 to 12.5) | 216.4 (204.2 to 216.4) |
| RSS peak (MiB) | 13.9 (13.9 to 13.9) | 14.0 (14.0 to 14.3) | 240.8 (231.8 to 241.7) |
| RSS at end (MiB) | 13.9 (13.9 to 13.9) | 14.0 (14.0 to 14.3) | 240.8 (231.8 to 241.7) |
| RSS after the settle pause (MiB) | 13.9 (13.9 to 13.9) | 14.0 (14.0 to 14.3) | 237.2 (229.1 to 239.1) |
| Broker read_bytes (MiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |
| Broker write_bytes per msg | 39 (38 to 52) | 38 (37 to 38) | 0 (0 to 0) |
| cgroup block writes per msg | 0 (0 to 17) | 0 (0 to 0) | 0 (0 to 0) |
| Device flushes (whole disk) | 0 (0 to 1) | 0 (0 to 0) | 0 (0 to 0) |
| Bench client CPU (s) | 0.11 (0.09 to 0.12) | 0.10 (0.09 to 0.13) | 0.16 (0.16 to 0.17) |

### idle-after: idle 2 s

| Metric | arteria | arteria-interval | rabbitmq-classic |
| --- | ---: | ---: | ---: |
| Broker CPU, average cores | 0.0000 (0.0000 to 0.0000) | 0.0000 (0.0000 to 0.0050) | 0.0000 (0.0000 to 0.0050) |
| RSS (MiB) | 13.9 (13.9 to 13.9) | 14.0 (14.0 to 14.3) | 229.7 (221.5 to 232.6) |
| Threads | 4 (4 to 4) | 8 (8 to 8) | 69 (69 to 69) |
| Broker write_bytes (KiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |

### idle-restarted: idle 2 s

| Metric | arteria | arteria-interval | rabbitmq-classic |
| --- | ---: | ---: | ---: |
| Broker CPU, average cores | 0.0000 (0.0000 to 0.0000) | 0.0000 (0.0000 to 0.0050) | 0.0000 (0.0000 to 0.0000) |
| RSS (MiB) | 19.7 (19.7 to 19.7) | 19.7 (19.7 to 19.7) | 192.4 (190.9 to 197.7) |
| Threads | 1 (1 to 1) | 1 (1 to 1) | 69 (69 to 69) |
| Broker write_bytes (KiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |

