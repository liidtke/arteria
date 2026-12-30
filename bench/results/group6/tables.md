Each cell is the median of 3 runs, with the range in parentheses.

### Footprint

| Metric | arteria | arteria-interval | rabbitmq-classic |
| --- | ---: | ---: | ---: |
| Binary or image size (MB) | 3.3 (3.3 to 3.3) | 3.3 (3.3 to 3.3) | 256.6 (256.6 to 256.6) |
| Start to first accepted connection, empty data (ms) | 9 (9 to 17) | 16 (13 to 18) | 1,140 (1,122 to 1,222) |
| RabbitMQ's own reported start time (ms) | n/a | n/a | 1,103 (1,080 to 1,129) |
| Start on the data left by the runs (ms) | 28 (16 to 31) | 28 (22 to 32) | 1,366 (1,285 to 1,411) |
| Stop after the runs, SIGTERM to exit (ms) | 39 (3 to 50) | 46 (4 to 48) | 1,234 (1,214 to 1,364) |
| Data on disk after the runs, apparent (MiB) | 16.2 (16.2 to 16.2) | 16.2 (16.2 to 16.2) | 0.2 (0.2 to 0.2) |
| Data on disk after the runs, allocated (MiB) | 16.2 (16.2 to 16.2) | 16.2 (16.2 to 16.2) | 0.2 (0.2 to 0.2) |

Arteria binary started directly (no systemd-run), empty data dir, 5 times: median 2.6 ms, min 2.3, max 8.5; RSS at that moment 4.8 MiB.

### idle-start: idle 2 s

| Metric | arteria | arteria-interval | rabbitmq-classic |
| --- | ---: | ---: | ---: |
| Broker CPU, average cores | 0.0000 (0.0000 to 0.0000) | 0.0000 (0.0000 to 0.0000) | 0.0050 (0.0000 to 0.0050) |
| RSS (MiB) | 7.0 (7.0 to 7.2) | 7.1 (7.0 to 7.2) | 206.4 (204.4 to 207.6) |
| Threads | 3 (3 to 3) | 3 (3 to 3) | 69 (69 to 69) |
| Broker write_bytes (KiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) | 48.0 (16.0 to 56.0) |

### mixed-warmup: publish+consume

800 mixed messages, bodies averaging 397 B, 2 publisher(s) x 256 unconfirmed, 4 consumers

| Metric | arteria | arteria-interval | rabbitmq-classic |
| --- | ---: | ---: | ---: |
| Published msg/s | 61,658 (42,088 to 70,900) | 138,312 (133,645 to 179,472) | 78,001 (36,540 to 91,371) |
| Confirm latency p50 (ms) | 3.24 (2.65 to 3.40) | 1.22 (1.05 to 1.27) | 2.70 (2.16 to 2.87) |
| Confirm latency p99 (ms) | 3.55 (3.35 to 4.71) | 2.13 (1.90 to 2.29) | 4.60 (4.45 to 4.67) |
| Confirm latency p99.9 (ms) | 3.55 (3.36 to 5.17) | 2.13 (1.91 to 2.30) | 4.69 (4.61 to 6.53) |
| Consumed msg/s | 61,401 (41,905 to 70,373) | 132,086 (129,218 to 169,296) | 79,348 (37,465 to 93,717) |
| Wall time (s) | 0.01 (0.01 to 0.02) | 0.01 (0.01 to 0.01) | 0.01 (0.01 to 0.02) |
| Broker CPU (s) | 0.00 (0.00 to 0.01) | 0.01 (0.00 to 0.01) | 0.05 (0.03 to 0.06) |
| Broker CPU, average cores | 0.00 (0.00 to 0.77) | 1.67 (0.00 to 1.67) | 3.33 (2.73 to 4.55) |
| Broker CPU-s per 100k msgs | 0.00 (0.00 to 1.25) | 1.25 (0.00 to 1.25) | 6.25 (3.75 to 7.50) |
| RSS before (MiB) | 7.2 (7.2 to 7.3) | 7.3 (7.2 to 7.3) | 200.2 (197.9 to 201.0) |
| RSS peak (MiB) | 8.5 (8.4 to 8.5) | 8.4 (8.3 to 8.4) | 204.7 (204.1 to 206.0) |
| RSS at end (MiB) | 8.5 (8.4 to 8.5) | 8.4 (8.3 to 8.4) | 204.7 (204.1 to 206.0) |
| RSS after the settle pause (MiB) | 8.5 (8.4 to 8.5) | 8.4 (8.3 to 8.4) | 201.3 (200.4 to 202.9) |
| Broker read_bytes (MiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |
| Broker write_bytes per msg | 1,556 (1,516 to 1,700) | 860 (819 to 886) | 799 (681 to 942) |
| cgroup block writes per msg | 1,562 (1,516 to 1,710) | 164 (118 to 241) | 0 (0 to 97) |
| Device flushes (whole disk) | 10 (9 to 11) | 2 (1 to 2) | 0 (0 to 1) |
| Bench client CPU (s) | 0.04 (0.04 to 0.05) | 0.04 (0.03 to 0.05) | 0.05 (0.04 to 0.07) |

### mixed-steady: publish+consume

3500 mixed messages, bodies averaging 413 B, 2 publisher(s) x 256 unconfirmed, 4 consumers

| Metric | arteria | arteria-interval | rabbitmq-classic |
| --- | ---: | ---: | ---: |
| Published msg/s | 500 (500 to 500) | 500 (500 to 500) | 500 (500 to 500) |
| Confirm latency p50 (ms) | 1.04 (1.04 to 1.05) | 0.03 (0.03 to 0.03) | 0.18 (0.14 to 0.18) |
| Confirm latency p99 (ms) | 1.46 (1.38 to 1.61) | 0.10 (0.09 to 0.17) | 0.37 (0.27 to 0.39) |
| Confirm latency p99.9 (ms) | 4.92 (4.75 to 5.00) | 0.18 (0.14 to 13.50) | 1.24 (1.12 to 10.87) |
| Consumed msg/s | 500 (500 to 500) | 500 (500 to 500) | 500 (500 to 500) |
| Wall time (s) | 7.00 (7.00 to 7.00) | 7.00 (7.00 to 7.00) | 7.00 (7.00 to 7.00) |
| Broker CPU (s) | 0.34 (0.33 to 0.36) | 0.15 (0.14 to 0.16) | 0.90 (0.73 to 0.92) |
| Broker CPU, average cores | 0.05 (0.05 to 0.05) | 0.02 (0.02 to 0.02) | 0.13 (0.10 to 0.13) |
| Broker CPU-s per 100k msgs | 9.71 (9.43 to 10.29) | 4.29 (4.00 to 4.57) | 25.71 (20.86 to 26.29) |
| RSS before (MiB) | 8.3 (8.3 to 8.4) | 8.4 (8.3 to 8.4) | 197.4 (193.5 to 199.1) |
| RSS peak (MiB) | 9.4 (9.2 to 9.4) | 9.4 (9.4 to 9.4) | 197.4 (194.0 to 199.4) |
| RSS at end (MiB) | 9.4 (9.2 to 9.4) | 9.4 (9.4 to 9.4) | 174.6 (173.4 to 179.0) |
| RSS after the settle pause (MiB) | 9.4 (9.2 to 9.4) | 9.4 (9.4 to 9.4) | 173.7 (173.3 to 177.1) |
| Broker read_bytes (MiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |
| Broker write_bytes per msg | 77,797 (77,320 to 82,127) | 3,171 (3,072 to 3,753) | 15,605 (15,578 to 15,615) |
| cgroup block writes per msg | 81,906 (81,466 to 86,247) | 3,303 (3,205 to 3,868) | 13 (13 to 22) |
| Device flushes (whole disk) | 3,540 (3,538 to 3,545) | 127 (126 to 139) | 8 (3 to 22) |
| Bench client CPU (s) | 0.95 (0.91 to 1.20) | 0.96 (0.77 to 0.99) | 1.44 (1.14 to 1.58) |

### mixed-burst: publish+consume

10000 mixed messages, bodies averaging 398 B, 2 publisher(s) x 256 unconfirmed, 4 consumers

| Metric | arteria | arteria-interval | rabbitmq-classic |
| --- | ---: | ---: | ---: |
| Published msg/s | 82,486 (45,552 to 90,562) | 166,705 (164,021 to 168,663) | 105,973 (96,441 to 118,674) |
| Confirm latency p50 (ms) | 2.81 (2.47 to 3.73) | 1.38 (1.38 to 1.43) | 2.23 (1.97 to 2.40) |
| Confirm latency p99 (ms) | 4.32 (3.79 to 23.42) | 2.06 (1.84 to 2.36) | 4.59 (3.82 to 5.78) |
| Confirm latency p99.9 (ms) | 4.81 (4.20 to 23.51) | 2.27 (2.06 to 3.31) | 5.08 (4.36 to 7.29) |
| Consumed msg/s | 82,489 (45,544 to 90,224) | 165,108 (162,749 to 166,893) | 106,197 (96,849 to 119,002) |
| Wall time (s) | 0.12 (0.11 to 0.22) | 0.06 (0.06 to 0.06) | 0.10 (0.08 to 0.10) |
| Broker CPU (s) | 0.08 (0.07 to 0.08) | 0.06 (0.05 to 0.06) | 0.50 (0.46 to 0.54) |
| Broker CPU, average cores | 0.58 (0.36 to 0.72) | 0.97 (0.83 to 0.98) | 5.26 (5.14 to 5.48) |
| Broker CPU-s per 100k msgs | 0.80 (0.70 to 0.80) | 0.60 (0.50 to 0.60) | 5.00 (4.60 to 5.40) |
| RSS before (MiB) | 9.4 (9.2 to 9.4) | 9.4 (9.4 to 9.4) | 173.4 (172.9 to 173.8) |
| RSS peak (MiB) | 11.1 (10.9 to 11.1) | 11.1 (11.1 to 11.2) | 190.9 (189.8 to 193.6) |
| RSS at end (MiB) | 11.1 (10.9 to 11.1) | 11.1 (11.1 to 11.2) | 190.9 (189.8 to 193.6) |
| RSS after the settle pause (MiB) | 11.1 (10.9 to 11.1) | 11.1 (11.1 to 11.2) | 188.9 (187.9 to 191.3) |
| Broker read_bytes (MiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |
| Broker write_bytes per msg | 1,645 (1,623 to 1,670) | 711 (707 to 716) | 719 (718 to 723) |
| cgroup block writes per msg | 1,670 (1,638 to 1,670) | 47 (11 to 58) | 0 (0 to 0) |
| Device flushes (whole disk) | 95 (92 to 99) | 2 (1 to 3) | 0 (0 to 0) |
| Bench client CPU (s) | 0.52 (0.50 to 0.56) | 0.52 (0.50 to 0.52) | 0.53 (0.45 to 0.55) |

### mixed-backlog: publish+consume

10000 mixed messages, bodies averaging 398 B, 2 publisher(s) x 256 unconfirmed, 2 consumers

| Metric | arteria | arteria-interval | rabbitmq-classic |
| --- | ---: | ---: | ---: |
| Published msg/s | 94,276 (59,643 to 100,070) | 278,976 (274,791 to 285,380) | 110,389 (107,114 to 132,515) |
| Confirm latency p50 (ms) | 2.25 (2.15 to 4.11) | 0.78 (0.66 to 0.81) | 2.13 (1.81 to 2.25) |
| Confirm latency p99 (ms) | 3.47 (3.47 to 13.65) | 1.19 (0.91 to 1.27) | 3.69 (3.36 to 3.87) |
| Confirm latency p99.9 (ms) | 3.56 (3.55 to 13.69) | 1.38 (1.25 to 6.18) | 4.06 (3.98 to 4.32) |
| Consumed msg/s | 94,282 (59,643 to 101,072) | 278,255 (271,938 to 282,969) | 110,571 (107,417 to 133,263) |
| Wall time (s) | 0.11 (0.10 to 0.17) | 0.04 (0.04 to 0.04) | 0.09 (0.08 to 0.09) |
| Broker CPU (s) | 0.05 (0.04 to 0.06) | 0.03 (0.03 to 0.04) | 0.38 (0.32 to 0.39) |
| Broker CPU, average cores | 0.40 (0.30 to 0.57) | 0.83 (0.83 to 1.08) | 4.18 (4.15 to 4.21) |
| Broker CPU-s per 100k msgs | 0.50 (0.40 to 0.60) | 0.30 (0.30 to 0.40) | 3.80 (3.20 to 3.90) |
| RSS before (MiB) | 10.9 (10.9 to 11.1) | 11.0 (10.8 to 11.1) | 186.1 (186.0 to 188.8) |
| RSS peak (MiB) | 12.2 (11.9 to 12.6) | 11.9 (11.7 to 11.9) | 210.8 (210.2 to 215.7) |
| RSS at end (MiB) | 12.2 (11.9 to 12.6) | 11.9 (11.7 to 11.9) | 210.8 (210.2 to 215.7) |
| RSS after the settle pause (MiB) | 12.2 (11.9 to 12.6) | 11.9 (11.7 to 11.9) | 208.0 (206.8 to 213.3) |
| Broker read_bytes (MiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |
| Broker write_bytes per msg | 1,733 (1,610 to 1,770) | 686 (685 to 690) | 956 (939 to 991) |
| cgroup block writes per msg | 1,754 (1,629 to 1,810) | 11 (9 to 13) | 0 (0 to 0) |
| Device flushes (whole disk) | 96 (92 to 106) | 1 (1 to 1) | 0 (0 to 0) |
| Bench client CPU (s) | 0.33 (0.25 to 0.34) | 0.32 (0.31 to 0.35) | 0.35 (0.29 to 0.36) |

### mixed-backlog: drain

5000 mixed messages, bodies averaging 398 B, 4 consumers draining the backlog

| Metric | arteria | arteria-interval | rabbitmq-classic |
| --- | ---: | ---: | ---: |
| Consumed msg/s | 243,977 (193,414 to 265,656) | 245,231 (192,438 to 256,700) | 118,769 (112,352 to 125,734) |
| Wall time (s) | 0.02 (0.02 to 0.03) | 0.02 (0.02 to 0.03) | 0.04 (0.04 to 0.04) |
| Broker CPU (s) | 0.01 (0.01 to 0.03) | 0.02 (0.02 to 0.03) | 0.14 (0.14 to 0.15) |
| Broker CPU, average cores | 0.50 (0.45 to 1.15) | 1.00 (0.95 to 1.15) | 3.33 (3.33 to 3.50) |
| Broker CPU-s per 100k msgs | 0.20 (0.20 to 0.60) | 0.40 (0.40 to 0.60) | 2.80 (2.80 to 3.00) |
| RSS before (MiB) | 12.2 (11.9 to 12.6) | 11.9 (11.7 to 11.9) | 204.8 (203.6 to 210.4) |
| RSS peak (MiB) | 13.4 (13.3 to 13.5) | 13.2 (13.0 to 13.4) | 232.0 (230.5 to 240.1) |
| RSS at end (MiB) | 13.4 (13.3 to 13.5) | 13.2 (13.0 to 13.4) | 232.0 (230.5 to 240.1) |
| RSS after the settle pause (MiB) | 13.4 (13.3 to 13.5) | 13.2 (13.0 to 13.4) | 229.5 (227.6 to 237.0) |
| Broker read_bytes (MiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |
| Broker write_bytes per msg | 39 (34 to 53) | 34 (32 to 34) | 0 (0 to 24) |
| cgroup block writes per msg | 0 (0 to 16) | 0 (0 to 0) | 0 (0 to 0) |
| Device flushes (whole disk) | 0 (0 to 1) | 0 (0 to 0) | 0 (0 to 0) |
| Bench client CPU (s) | 0.13 (0.12 to 0.14) | 0.13 (0.10 to 0.16) | 0.16 (0.16 to 0.17) |

### idle-after: idle 2 s

| Metric | arteria | arteria-interval | rabbitmq-classic |
| --- | ---: | ---: | ---: |
| Broker CPU, average cores | 0.0000 (0.0000 to 0.0000) | 0.0000 (0.0000 to 0.0000) | 0.0050 (0.0000 to 0.0050) |
| RSS (MiB) | 13.4 (13.3 to 13.5) | 13.2 (13.0 to 13.4) | 222.3 (220.2 to 229.5) |
| Threads | 5 (5 to 6) | 9 (9 to 9) | 69 (69 to 69) |
| Broker write_bytes (KiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |

### idle-restarted: idle 2 s

| Metric | arteria | arteria-interval | rabbitmq-classic |
| --- | ---: | ---: | ---: |
| Broker CPU, average cores | 0.0000 (0.0000 to 0.0000) | 0.0000 (0.0000 to 0.0000) | 0.0000 (0.0000 to 0.0000) |
| RSS (MiB) | 11.2 (11.2 to 11.6) | 11.2 (9.6 to 11.3) | 197.7 (192.3 to 200.0) |
| Threads | 3 (3 to 3) | 3 (3 to 3) | 69 (69 to 69) |
| Broker write_bytes (KiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |

