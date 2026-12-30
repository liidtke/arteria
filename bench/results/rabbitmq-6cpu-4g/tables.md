Each cell is the median of 3 runs, with the range in parentheses.

### Footprint

| Metric | arteria | arteria-interval | rabbitmq-classic |
| --- | ---: | ---: | ---: |
| Binary or image size (MB) | 3.3 (3.3 to 3.3) | 3.3 (3.3 to 3.3) | 256.6 (256.6 to 256.6) |
| Start to first accepted connection, empty data (ms) | 9 (9 to 17) | 19 (19 to 20) | 1,072 (1,069 to 1,103) |
| RabbitMQ's own reported start time (ms) | n/a | n/a | 1,013 (1,005 to 1,038) |
| Start on the data left by the runs (ms) | 22 (19 to 29) | 35 (28 to 37) | 1,120 (1,114 to 1,278) |
| Stop after the runs, SIGTERM to exit (ms) | 6 (3 to 42) | 47 (39 to 48) | 1,225 (1,216 to 1,232) |
| Data on disk after the runs, apparent (MiB) | 16.2 (16.2 to 16.2) | 16.2 (16.2 to 16.2) | 0.2 (0.2 to 0.2) |
| Data on disk after the runs, allocated (MiB) | 16.2 (16.2 to 16.2) | 16.2 (16.2 to 16.2) | 0.2 (0.2 to 0.2) |

Arteria binary started directly (no systemd-run), empty data dir, 5 times: median 4.6 ms, min 4.1, max 5.1; RSS at that moment 4.9 MiB.

### idle-start: idle 2 s

| Metric | arteria | arteria-interval | rabbitmq-classic |
| --- | ---: | ---: | ---: |
| Broker CPU, average cores | 0.0000 (0.0000 to 0.0000) | 0.0000 (0.0000 to 0.0000) | 0.0000 (0.0000 to 0.0000) |
| RSS (MiB) | 6.9 (6.9 to 7.0) | 7.0 (6.9 to 7.0) | 192.8 (192.6 to 197.1) |
| Threads | 3 (3 to 3) | 3 (3 to 3) | 69 (69 to 69) |
| Broker write_bytes (KiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) | 32.0 (16.0 to 48.0) |

### mixed-warmup: publish+consume

800 mixed messages, bodies averaging 397 B, 2 publisher(s) x 256 unconfirmed, 4 consumers

| Metric | arteria | arteria-interval | rabbitmq-classic |
| --- | ---: | ---: | ---: |
| Published msg/s | 61,096 (32,235 to 62,491) | 139,722 (132,256 to 148,878) | 83,676 (37,661 to 84,862) |
| Confirm latency p50 (ms) | 3.34 (2.94 to 3.36) | 1.32 (1.15 to 1.49) | 2.36 (2.23 to 2.49) |
| Confirm latency p99 (ms) | 3.86 (3.85 to 7.95) | 2.50 (2.18 to 2.93) | 4.04 (3.95 to 4.70) |
| Confirm latency p99.9 (ms) | 3.87 (3.85 to 7.97) | 2.51 (2.19 to 2.93) | 4.05 (3.98 to 6.14) |
| Consumed msg/s | 60,688 (32,036 to 62,219) | 130,914 (119,719 to 142,144) | 87,380 (38,206 to 87,887) |
| Wall time (s) | 0.01 (0.01 to 0.03) | 0.01 (0.01 to 0.01) | 0.01 (0.01 to 0.02) |
| Broker CPU (s) | 0.00 (0.00 to 0.01) | 0.01 (0.01 to 0.01) | 0.05 (0.05 to 0.05) |
| Broker CPU, average cores | 0.00 (0.00 to 0.77) | 1.67 (1.43 to 2.00) | 5.00 (2.27 to 5.00) |
| Broker CPU-s per 100k msgs | 0.00 (0.00 to 1.25) | 1.25 (1.25 to 1.25) | 6.25 (6.25 to 6.25) |
| RSS before (MiB) | 7.1 (7.0 to 7.2) | 7.1 (7.1 to 7.1) | 187.6 (187.0 to 192.3) |
| RSS peak (MiB) | 8.2 (8.2 to 8.3) | 8.3 (8.2 to 8.4) | 190.9 (189.5 to 194.5) |
| RSS at end (MiB) | 8.2 (8.2 to 8.3) | 8.3 (8.2 to 8.4) | 190.9 (189.5 to 194.5) |
| RSS after the settle pause (MiB) | 8.2 (8.2 to 8.3) | 8.3 (8.2 to 8.4) | 189.6 (187.8 to 192.7) |
| Broker read_bytes (MiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |
| Broker write_bytes per msg | 1,597 (1,398 to 1,623) | 932 (886 to 963) | 635 (548 to 957) |
| cgroup block writes per msg | 1,608 (1,393 to 1,628) | 200 (179 to 261) | 0 (0 to 97) |
| Device flushes (whole disk) | 10 (8 to 10) | 2 (2 to 2) | 0 (0 to 1) |
| Bench client CPU (s) | 0.04 (0.04 to 0.08) | 0.04 (0.03 to 0.04) | 0.06 (0.05 to 0.07) |

### mixed-steady: publish+consume

3500 mixed messages, bodies averaging 413 B, 2 publisher(s) x 256 unconfirmed, 4 consumers

| Metric | arteria | arteria-interval | rabbitmq-classic |
| --- | ---: | ---: | ---: |
| Published msg/s | 500 (500 to 500) | 500 (500 to 500) | 500 (500 to 500) |
| Confirm latency p50 (ms) | 1.05 (1.05 to 1.06) | 0.04 (0.04 to 0.04) | 0.19 (0.18 to 0.19) |
| Confirm latency p99 (ms) | 10.71 (2.09 to 14.05) | 0.27 (0.24 to 0.38) | 0.37 (0.36 to 0.66) |
| Confirm latency p99.9 (ms) | 74.92 (4.85 to 78.02) | 1.31 (1.24 to 1.52) | 2.07 (1.35 to 2.47) |
| Consumed msg/s | 500 (500 to 500) | 500 (500 to 500) | 500 (500 to 500) |
| Wall time (s) | 7.00 (7.00 to 7.00) | 7.00 (7.00 to 7.00) | 7.00 (7.00 to 7.00) |
| Broker CPU (s) | 0.36 (0.35 to 0.38) | 0.16 (0.16 to 0.17) | 0.96 (0.95 to 1.03) |
| Broker CPU, average cores | 0.05 (0.05 to 0.05) | 0.02 (0.02 to 0.02) | 0.14 (0.14 to 0.15) |
| Broker CPU-s per 100k msgs | 10.29 (10.00 to 10.86) | 4.57 (4.57 to 4.86) | 27.43 (27.14 to 29.43) |
| RSS before (MiB) | 8.1 (8.0 to 8.2) | 8.1 (8.1 to 8.2) | 186.8 (185.5 to 190.6) |
| RSS peak (MiB) | 9.1 (9.1 to 9.3) | 9.3 (9.1 to 9.3) | 187.2 (185.6 to 190.8) |
| RSS at end (MiB) | 9.1 (9.1 to 9.3) | 9.3 (9.1 to 9.3) | 170.6 (169.8 to 171.4) |
| RSS after the settle pause (MiB) | 9.1 (9.1 to 9.3) | 9.3 (9.1 to 9.3) | 169.4 (167.1 to 170.4) |
| Broker read_bytes (MiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |
| Broker write_bytes per msg | 80,220 (77,173 to 82,188) | 3,483 (2,896 to 3,695) | 15,665 (15,634 to 22,182) |
| cgroup block writes per msg | 84,285 (81,288 to 86,305) | 3,595 (3,009 to 3,794) | 13 (13 to 22) |
| Device flushes (whole disk) | 3,512 (3,499 to 3,532) | 115 (111 to 115) | 10 (1 to 25) |
| Bench client CPU (s) | 0.91 (0.87 to 1.15) | 0.97 (0.90 to 1.00) | 1.41 (1.32 to 1.58) |

### mixed-burst: publish+consume

10000 mixed messages, bodies averaging 398 B, 2 publisher(s) x 256 unconfirmed, 4 consumers

| Metric | arteria | arteria-interval | rabbitmq-classic |
| --- | ---: | ---: | ---: |
| Published msg/s | 96,188 (89,909 to 99,127) | 176,854 (165,945 to 180,517) | 101,683 (96,166 to 101,871) |
| Confirm latency p50 (ms) | 2.47 (2.24 to 2.55) | 1.32 (1.31 to 1.43) | 2.32 (2.24 to 2.38) |
| Confirm latency p99 (ms) | 4.84 (3.89 to 8.13) | 1.94 (1.90 to 2.48) | 4.74 (4.51 to 5.77) |
| Confirm latency p99.9 (ms) | 4.94 (3.96 to 9.25) | 1.98 (1.95 to 2.62) | 5.71 (5.56 to 6.03) |
| Consumed msg/s | 95,802 (89,896 to 99,020) | 175,363 (163,478 to 177,905) | 101,767 (96,336 to 102,029) |
| Wall time (s) | 0.10 (0.10 to 0.11) | 0.06 (0.06 to 0.06) | 0.10 (0.10 to 0.10) |
| Broker CPU (s) | 0.08 (0.07 to 0.08) | 0.06 (0.06 to 0.06) | 0.50 (0.49 to 0.51) |
| Broker CPU, average cores | 0.72 (0.69 to 0.76) | 1.03 (0.97 to 1.05) | 4.95 (4.90 to 5.05) |
| Broker CPU-s per 100k msgs | 0.80 (0.70 to 0.80) | 0.60 (0.60 to 0.60) | 5.00 (4.90 to 5.10) |
| RSS before (MiB) | 9.1 (9.1 to 9.3) | 9.3 (9.1 to 9.3) | 166.5 (166.0 to 167.8) |
| RSS peak (MiB) | 10.8 (10.8 to 11.0) | 10.9 (10.8 to 10.9) | 180.6 (180.3 to 181.9) |
| RSS at end (MiB) | 10.8 (10.8 to 11.0) | 10.9 (10.8 to 10.9) | 180.6 (180.3 to 181.9) |
| RSS after the settle pause (MiB) | 10.8 (10.8 to 11.0) | 10.9 (10.8 to 10.9) | 179.0 (178.9 to 180.0) |
| Broker read_bytes (MiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |
| Broker write_bytes per msg | 1,624 (1,574 to 1,645) | 712 (707 to 713) | 693 (678 to 729) |
| cgroup block writes per msg | 1,620 (1,570 to 1,663) | 17 (11 to 54) | 0 (0 to 0) |
| Device flushes (whole disk) | 83 (83 to 88) | 2 (1 to 2) | 0 (0 to 0) |
| Bench client CPU (s) | 0.45 (0.45 to 0.52) | 0.50 (0.43 to 0.53) | 0.54 (0.48 to 0.54) |

### mixed-backlog: publish+consume

10000 mixed messages, bodies averaging 398 B, 2 publisher(s) x 256 unconfirmed, 2 consumers

| Metric | arteria | arteria-interval | rabbitmq-classic |
| --- | ---: | ---: | ---: |
| Published msg/s | 96,243 (94,273 to 99,986) | 262,712 (253,905 to 291,543) | 111,863 (109,715 to 112,982) |
| Confirm latency p50 (ms) | 2.21 (2.15 to 2.52) | 0.76 (0.74 to 0.83) | 2.16 (2.14 to 2.17) |
| Confirm latency p99 (ms) | 4.13 (3.37 to 7.26) | 1.39 (1.20 to 5.82) | 4.12 (3.60 to 4.18) |
| Confirm latency p99.9 (ms) | 4.22 (3.42 to 9.28) | 1.62 (1.48 to 6.12) | 4.55 (4.51 to 4.79) |
| Consumed msg/s | 97,177 (94,269 to 99,943) | 261,692 (251,700 to 289,337) | 112,197 (110,116 to 113,485) |
| Wall time (s) | 0.10 (0.10 to 0.11) | 0.04 (0.04 to 0.04) | 0.09 (0.09 to 0.09) |
| Broker CPU (s) | 0.06 (0.06 to 0.07) | 0.04 (0.03 to 0.04) | 0.37 (0.37 to 0.37) |
| Broker CPU, average cores | 0.60 (0.56 to 0.67) | 1.00 (0.86 to 1.03) | 4.11 (4.02 to 4.16) |
| Broker CPU-s per 100k msgs | 0.60 (0.60 to 0.70) | 0.40 (0.30 to 0.40) | 3.70 (3.70 to 3.70) |
| RSS before (MiB) | 10.8 (10.8 to 11.0) | 10.9 (10.8 to 10.9) | 177.3 (173.9 to 177.9) |
| RSS peak (MiB) | 12.3 (11.6 to 12.5) | 12.3 (11.8 to 12.4) | 201.4 (198.8 to 202.2) |
| RSS at end (MiB) | 12.3 (11.6 to 12.5) | 12.3 (11.8 to 12.4) | 201.4 (198.8 to 202.2) |
| RSS after the settle pause (MiB) | 12.3 (11.6 to 12.5) | 12.3 (11.8 to 12.4) | 199.6 (196.7 to 199.8) |
| Broker read_bytes (MiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |
| Broker write_bytes per msg | 1,647 (1,591 to 1,701) | 688 (688 to 688) | 941 (940 to 953) |
| cgroup block writes per msg | 1,668 (1,618 to 1,739) | 12 (11 to 15) | 0 (0 to 0) |
| Device flushes (whole disk) | 94 (88 to 97) | 1 (1 to 1) | 0 (0 to 0) |
| Bench client CPU (s) | 0.31 (0.31 to 0.33) | 0.33 (0.31 to 0.34) | 0.33 (0.32 to 0.35) |

### mixed-backlog: drain

5000 mixed messages, bodies averaging 398 B, 4 consumers draining the backlog

| Metric | arteria | arteria-interval | rabbitmq-classic |
| --- | ---: | ---: | ---: |
| Consumed msg/s | 226,262 (217,603 to 248,325) | 226,171 (210,653 to 233,080) | 119,752 (111,303 to 119,773) |
| Wall time (s) | 0.02 (0.02 to 0.02) | 0.02 (0.02 to 0.02) | 0.04 (0.04 to 0.04) |
| Broker CPU (s) | 0.02 (0.02 to 0.03) | 0.02 (0.02 to 0.02) | 0.13 (0.12 to 0.13) |
| Broker CPU, average cores | 0.95 (0.91 to 1.30) | 0.91 (0.83 to 0.91) | 2.89 (2.86 to 3.02) |
| Broker CPU-s per 100k msgs | 0.40 (0.40 to 0.60) | 0.40 (0.40 to 0.40) | 2.60 (2.40 to 2.60) |
| RSS before (MiB) | 11.7 (11.6 to 12.3) | 12.3 (11.8 to 12.4) | 196.4 (191.1 to 197.2) |
| RSS peak (MiB) | 12.7 (12.5 to 13.3) | 13.3 (12.8 to 13.3) | 219.4 (218.3 to 222.1) |
| RSS at end (MiB) | 12.7 (12.5 to 13.3) | 13.3 (12.8 to 13.3) | 219.4 (218.3 to 222.1) |
| RSS after the settle pause (MiB) | 12.7 (12.5 to 13.3) | 13.3 (12.8 to 13.3) | 217.1 (216.5 to 219.8) |
| Broker read_bytes (MiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |
| Broker write_bytes per msg | 34 (34 to 39) | 39 (34 to 39) | 0 (0 to 0) |
| cgroup block writes per msg | 0 (0 to 0) | 0 (0 to 0) | 0 (0 to 0) |
| Device flushes (whole disk) | 0 (0 to 0) | 0 (0 to 0) | 0 (0 to 0) |
| Bench client CPU (s) | 0.12 (0.11 to 0.14) | 0.13 (0.13 to 0.13) | 0.15 (0.15 to 0.16) |

### idle-after: idle 2 s

| Metric | arteria | arteria-interval | rabbitmq-classic |
| --- | ---: | ---: | ---: |
| Broker CPU, average cores | 0.0000 (0.0000 to 0.0050) | 0.0000 (0.0000 to 0.0000) | 0.0050 (0.0000 to 0.0050) |
| RSS (MiB) | 12.7 (12.5 to 13.3) | 13.3 (12.8 to 13.3) | 211.5 (210.9 to 214.3) |
| Threads | 8 (5 to 9) | 9 (9 to 9) | 69 (69 to 69) |
| Broker write_bytes (KiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |

### idle-restarted: idle 2 s

| Metric | arteria | arteria-interval | rabbitmq-classic |
| --- | ---: | ---: | ---: |
| Broker CPU, average cores | 0.0000 (0.0000 to 0.0000) | 0.0000 (0.0000 to 0.0050) | 0.0000 (0.0000 to 0.0000) |
| RSS (MiB) | 11.1 (11.1 to 11.2) | 11.2 (11.1 to 11.5) | 186.4 (186.0 to 188.9) |
| Threads | 3 (3 to 3) | 3 (3 to 3) | 69 (69 to 69) |
| Broker write_bytes (KiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |

