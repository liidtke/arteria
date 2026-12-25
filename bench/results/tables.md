Each cell is the median of 3 runs, with the range in parentheses.

### Footprint

| Metric | arteria | arteria-interval | rabbitmq-classic |
| --- | ---: | ---: | ---: |
| Binary or image size (MB) | 1.9 (1.9 to 1.9) | 1.9 (1.9 to 1.9) | 256.6 (256.6 to 256.6) |
| Start to first accepted connection, empty data (ms) | 9 (9 to 16) | 16 (13 to 16) | 1,147 (1,135 to 1,162) |
| RabbitMQ's own reported start time (ms) | n/a | n/a | 1,072 (1,065 to 1,086) |
| Start on the data left by the runs (ms) | 17 (17 to 22) | 17 (15 to 26) | 1,563 (1,532 to 1,597) |
| Stop after the runs, SIGTERM to exit (ms) | 8 (6 to 50) | 8 (7 to 48) | 1,221 (1,219 to 1,229) |
| Data on disk after the runs, apparent (MiB) | 16.2 (16.2 to 16.2) | 16.2 (16.2 to 16.2) | 0.2 (0.2 to 0.2) |
| Data on disk after the runs, allocated (MiB) | 16.2 (16.2 to 16.2) | 16.2 (16.2 to 16.2) | 0.2 (0.2 to 0.2) |

Arteria binary started directly (no systemd-run), empty data dir, 5 times: median 4.8 ms, min 2.5, max 5.0; RSS at that moment 3.7 MiB.

### idle-start: idle 2 s

| Metric | arteria | arteria-interval | rabbitmq-classic |
| --- | ---: | ---: | ---: |
| Broker CPU, average cores | 0.0000 (0.0000 to 0.0000) | 0.0000 (0.0000 to 0.0000) | 0.0000 (0.0000 to 0.0050) |
| RSS (MiB) | 3.7 (3.7 to 3.7) | 3.7 (3.6 to 3.7) | 207.3 (200.0 to 210.4) |
| Threads | 1 (1 to 1) | 1 (1 to 1) | 69 (69 to 69) |
| Broker write_bytes (KiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) | 32.0 (4.0 to 48.0) |

### mixed-warmup: publish+consume

800 mixed messages, bodies averaging 397 B, 2 publisher(s) x 256 unconfirmed, 4 consumers

| Metric | arteria | arteria-interval | rabbitmq-classic |
| --- | ---: | ---: | ---: |
| Published msg/s | 46,569 (26,116 to 51,127) | 93,498 (90,974 to 104,865) | 48,344 (37,152 to 81,583) |
| Confirm latency p50 (ms) | 4.71 (3.81 to 6.71) | 1.72 (1.66 to 1.85) | 2.66 (2.57 to 3.62) |
| Confirm latency p99 (ms) | 6.50 (6.39 to 12.51) | 4.67 (3.49 to 4.82) | 4.61 (3.78 to 9.67) |
| Confirm latency p99.9 (ms) | 6.51 (6.39 to 12.52) | 4.68 (3.50 to 4.83) | 5.88 (3.79 to 9.68) |
| Consumed msg/s | 46,585 (26,041 to 51,146) | 93,322 (90,901 to 104,792) | 48,849 (37,372 to 84,921) |
| Wall time (s) | 0.02 (0.02 to 0.03) | 0.01 (0.01 to 0.01) | 0.02 (0.01 to 0.02) |
| Broker CPU (s) | 0.01 (0.01 to 0.01) | 0.00 (0.00 to 0.01) | 0.05 (0.04 to 0.05) |
| Broker CPU, average cores | 0.59 (0.30 to 0.62) | 0.00 (0.00 to 1.43) | 2.94 (2.27 to 4.00) |
| Broker CPU-s per 100k msgs | 1.25 (1.25 to 1.25) | 0.00 (0.00 to 1.25) | 6.25 (5.00 to 6.25) |
| RSS before (MiB) | 3.9 (3.9 to 3.9) | 3.9 (3.8 to 3.9) | 199.6 (191.2 to 204.6) |
| RSS peak (MiB) | 4.9 (4.8 to 5.2) | 4.8 (4.8 to 4.8) | 206.0 (196.3 to 209.6) |
| RSS at end (MiB) | 4.9 (4.8 to 5.2) | 4.8 (4.8 to 4.8) | 206.0 (196.3 to 209.6) |
| RSS after the settle pause (MiB) | 4.9 (4.8 to 5.2) | 4.8 (4.8 to 4.8) | 201.6 (194.0 to 206.9) |
| Broker read_bytes (MiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |
| Broker write_bytes per msg | 1,516 (1,500 to 1,597) | 881 (819 to 1,004) | 886 (671 to 1,024) |
| cgroup block writes per msg | 1,516 (1,500 to 1,603) | 123 (102 to 205) | 0 (0 to 97) |
| Device flushes (whole disk) | 9 (9 to 10) | 2 (1 to 3) | 0 (0 to 1) |
| Bench client CPU (s) | 0.03 (0.02 to 0.08) | 0.02 (0.02 to 0.03) | 0.06 (0.05 to 0.06) |

### mixed-steady: publish+consume

3500 mixed messages, bodies averaging 413 B, 2 publisher(s) x 256 unconfirmed, 4 consumers

| Metric | arteria | arteria-interval | rabbitmq-classic |
| --- | ---: | ---: | ---: |
| Published msg/s | 500 (500 to 500) | 500 (500 to 500) | 500 (500 to 500) |
| Confirm latency p50 (ms) | 1.05 (1.05 to 1.05) | 0.04 (0.04 to 0.04) | 0.18 (0.17 to 0.18) |
| Confirm latency p99 (ms) | 2.07 (2.07 to 15.69) | 1.06 (1.03 to 1.08) | 0.33 (0.33 to 0.39) |
| Confirm latency p99.9 (ms) | 4.92 (4.88 to 77.86) | 1.40 (1.29 to 1.97) | 0.70 (0.61 to 1.40) |
| Consumed msg/s | 500 (500 to 500) | 500 (500 to 500) | 500 (500 to 500) |
| Wall time (s) | 7.00 (7.00 to 7.00) | 7.00 (7.00 to 7.00) | 7.00 (7.00 to 7.00) |
| Broker CPU (s) | 0.33 (0.32 to 0.34) | 0.18 (0.18 to 0.18) | 0.96 (0.94 to 0.96) |
| Broker CPU, average cores | 0.05 (0.05 to 0.05) | 0.03 (0.03 to 0.03) | 0.14 (0.13 to 0.14) |
| Broker CPU-s per 100k msgs | 9.43 (9.14 to 9.71) | 5.14 (5.14 to 5.14) | 27.43 (26.86 to 27.43) |
| RSS before (MiB) | 5.2 (4.9 to 6.6) | 4.8 (4.8 to 4.8) | 197.9 (192.1 to 202.2) |
| RSS peak (MiB) | 6.0 (5.6 to 7.4) | 5.7 (5.6 to 5.7) | 197.9 (192.8 to 202.4) |
| RSS at end (MiB) | 6.0 (5.6 to 7.4) | 5.7 (5.6 to 5.7) | 174.3 (172.0 to 179.6) |
| RSS after the settle pause (MiB) | 6.0 (5.6 to 7.4) | 5.7 (5.6 to 5.7) | 171.5 (171.0 to 178.5) |
| Broker read_bytes (MiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |
| Broker write_bytes per msg | 81,709 (76,481 to 81,924) | 2,930 (2,927 to 4,291) | 15,647 (15,634 to 15,667) |
| cgroup block writes per msg | 85,822 (80,532 to 86,038) | 3,032 (3,025 to 4,384) | 13 (13 to 22) |
| Device flushes (whole disk) | 3,533 (3,486 to 3,535) | 110 (108 to 114) | 1 (1 to 2) |
| Bench client CPU (s) | 0.85 (0.81 to 1.19) | 0.97 (0.95 to 0.99) | 1.44 (1.31 to 1.46) |

### mixed-burst: publish+consume

10000 mixed messages, bodies averaging 398 B, 2 publisher(s) x 256 unconfirmed, 4 consumers

| Metric | arteria | arteria-interval | rabbitmq-classic |
| --- | ---: | ---: | ---: |
| Published msg/s | 60,627 (55,988 to 64,561) | 146,664 (145,086 to 150,450) | 99,941 (99,916 to 100,008) |
| Confirm latency p50 (ms) | 3.85 (3.81 to 4.55) | 1.61 (1.61 to 1.64) | 2.39 (2.37 to 2.44) |
| Confirm latency p99 (ms) | 5.80 (5.64 to 6.83) | 2.87 (2.85 to 3.19) | 4.29 (4.27 to 4.39) |
| Confirm latency p99.9 (ms) | 6.52 (5.69 to 6.89) | 3.23 (3.21 to 3.27) | 4.88 (4.72 to 4.89) |
| Consumed msg/s | 60,620 (55,990 to 64,559) | 146,564 (145,098 to 150,367) | 100,163 (100,158 to 100,233) |
| Wall time (s) | 0.17 (0.15 to 0.18) | 0.07 (0.07 to 0.07) | 0.10 (0.10 to 0.10) |
| Broker CPU (s) | 0.08 (0.07 to 0.09) | 0.06 (0.06 to 0.07) | 0.54 (0.52 to 0.54) |
| Broker CPU, average cores | 0.51 (0.42 to 0.52) | 0.90 (0.87 to 1.01) | 5.40 (5.20 to 5.40) |
| Broker CPU-s per 100k msgs | 0.80 (0.70 to 0.90) | 0.60 (0.60 to 0.70) | 5.40 (5.20 to 5.40) |
| RSS before (MiB) | 6.0 (5.6 to 7.4) | 5.7 (5.6 to 5.7) | 170.7 (169.5 to 174.0) |
| RSS peak (MiB) | 9.3 (8.8 to 10.5) | 8.7 (8.7 to 8.7) | 191.0 (187.0 to 192.9) |
| RSS at end (MiB) | 9.3 (8.8 to 10.5) | 8.7 (8.7 to 8.7) | 191.0 (187.0 to 192.9) |
| RSS after the settle pause (MiB) | 9.3 (8.8 to 10.5) | 8.7 (8.7 to 8.7) | 188.2 (184.7 to 190.1) |
| Broker read_bytes (MiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |
| Broker write_bytes per msg | 1,612 (1,411 to 1,705) | 708 (707 to 713) | 711 (683 to 736) |
| cgroup block writes per msg | 1,607 (1,439 to 1,739) | 44 (12 to 45) | 0 (0 to 0) |
| Device flushes (whole disk) | 90 (81 to 107) | 2 (1 to 2) | 0 (0 to 0) |
| Bench client CPU (s) | 0.28 (0.25 to 0.37) | 0.27 (0.26 to 0.27) | 0.54 (0.52 to 0.55) |

### mixed-backlog: publish+consume

10000 mixed messages, bodies averaging 398 B, 2 publisher(s) x 256 unconfirmed, 2 consumers

| Metric | arteria | arteria-interval | rabbitmq-classic |
| --- | ---: | ---: | ---: |
| Published msg/s | 68,809 (60,435 to 70,459) | 215,627 (207,885 to 216,894) | 107,364 (104,374 to 109,556) |
| Confirm latency p50 (ms) | 3.48 (3.41 to 4.32) | 1.06 (1.05 to 1.14) | 2.22 (2.21 to 2.32) |
| Confirm latency p99 (ms) | 5.26 (4.72 to 7.94) | 2.78 (2.47 to 3.45) | 3.77 (3.69 to 5.20) |
| Confirm latency p99.9 (ms) | 5.35 (4.81 to 7.97) | 2.83 (2.58 to 3.50) | 4.86 (4.24 to 6.65) |
| Consumed msg/s | 68,807 (60,431 to 70,461) | 215,599 (207,902 to 216,882) | 107,549 (104,648 to 109,717) |
| Wall time (s) | 0.14 (0.14 to 0.17) | 0.05 (0.05 to 0.05) | 0.09 (0.09 to 0.10) |
| Broker CPU (s) | 0.06 (0.05 to 0.06) | 0.04 (0.04 to 0.05) | 0.39 (0.38 to 0.40) |
| Broker CPU, average cores | 0.36 (0.35 to 0.41) | 0.87 (0.85 to 1.02) | 4.13 (4.06 to 4.30) |
| Broker CPU-s per 100k msgs | 0.60 (0.50 to 0.60) | 0.40 (0.40 to 0.50) | 3.90 (3.80 to 4.00) |
| RSS before (MiB) | 9.3 (8.8 to 10.5) | 8.7 (8.7 to 8.7) | 182.8 (182.0 to 185.6) |
| RSS peak (MiB) | 11.6 (11.4 to 12.3) | 10.9 (10.8 to 11.0) | 209.1 (206.5 to 213.1) |
| RSS at end (MiB) | 11.6 (11.4 to 12.3) | 10.9 (10.8 to 11.0) | 209.1 (206.5 to 213.1) |
| RSS after the settle pause (MiB) | 11.6 (11.4 to 12.3) | 10.9 (10.8 to 11.0) | 206.3 (203.9 to 210.2) |
| Broker read_bytes (MiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |
| Broker write_bytes per msg | 1,702 (1,622 to 1,757) | 688 (686 to 688) | 954 (952 to 983) |
| cgroup block writes per msg | 1,724 (1,663 to 1,772) | 14 (11 to 14) | 0 (0 to 0) |
| Device flushes (whole disk) | 84 (81 to 106) | 1 (1 to 1) | 0 (0 to 0) |
| Bench client CPU (s) | 0.18 (0.18 to 0.22) | 0.20 (0.19 to 0.20) | 0.34 (0.33 to 0.35) |

### mixed-backlog: drain

5000 mixed messages, bodies averaging 398 B, 4 consumers draining the backlog

| Metric | arteria | arteria-interval | rabbitmq-classic |
| --- | ---: | ---: | ---: |
| Consumed msg/s | 237,123 (235,636 to 251,782) | 233,761 (228,209 to 236,808) | 109,376 (109,061 to 115,204) |
| Wall time (s) | 0.02 (0.02 to 0.02) | 0.02 (0.02 to 0.02) | 0.05 (0.04 to 0.05) |
| Broker CPU (s) | 0.02 (0.02 to 0.03) | 0.02 (0.01 to 0.02) | 0.14 (0.13 to 0.14) |
| Broker CPU, average cores | 0.95 (0.87 to 1.50) | 0.87 (0.45 to 0.91) | 3.04 (3.02 to 3.04) |
| Broker CPU-s per 100k msgs | 0.40 (0.40 to 0.60) | 0.40 (0.20 to 0.40) | 2.80 (2.60 to 2.80) |
| RSS before (MiB) | 11.6 (11.4 to 12.3) | 10.9 (10.8 to 11.0) | 203.2 (200.6 to 206.1) |
| RSS peak (MiB) | 13.4 (13.2 to 14.0) | 12.8 (12.6 to 13.0) | 228.4 (226.6 to 229.2) |
| RSS at end (MiB) | 13.4 (13.2 to 14.0) | 12.8 (12.6 to 13.0) | 228.4 (226.6 to 229.2) |
| RSS after the settle pause (MiB) | 13.4 (13.2 to 14.0) | 12.8 (12.6 to 13.0) | 225.1 (224.6 to 226.5) |
| Broker read_bytes (MiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |
| Broker write_bytes per msg | 39 (35 to 52) | 39 (38 to 39) | 0 (0 to 13) |
| cgroup block writes per msg | 0 (0 to 16) | 0 (0 to 0) | 0 (0 to 0) |
| Device flushes (whole disk) | 0 (0 to 1) | 0 (0 to 0) | 0 (0 to 0) |
| Bench client CPU (s) | 0.11 (0.10 to 0.12) | 0.11 (0.10 to 0.11) | 0.16 (0.15 to 0.17) |

### idle-after: idle 2 s

| Metric | arteria | arteria-interval | rabbitmq-classic |
| --- | ---: | ---: | ---: |
| Broker CPU, average cores | 0.0000 (0.0000 to 0.0000) | 0.0000 (0.0000 to 0.0050) | 0.0000 (0.0000 to 0.0050) |
| RSS (MiB) | 13.4 (13.2 to 14.0) | 12.8 (12.6 to 13.0) | 217.7 (217.5 to 219.7) |
| Threads | 5 (4 to 7) | 8 (8 to 8) | 69 (69 to 69) |
| Broker write_bytes (KiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |

### idle-restarted: idle 2 s

| Metric | arteria | arteria-interval | rabbitmq-classic |
| --- | ---: | ---: | ---: |
| Broker CPU, average cores | 0.0000 (0.0000 to 0.0000) | 0.0000 (0.0000 to 0.0050) | 0.0050 (0.0050 to 0.0100) |
| RSS (MiB) | 18.6 (18.5 to 18.6) | 18.5 (18.5 to 18.6) | 190.0 (189.5 to 191.8) |
| Threads | 1 (1 to 1) | 1 (1 to 1) | 69 (69 to 69) |
| Broker write_bytes (KiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |

