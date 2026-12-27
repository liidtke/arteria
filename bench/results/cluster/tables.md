Each cell is the median of 3 runs, with the range in parentheses.

### Footprint

| Metric | arteria-interval | arteria-cluster |
| --- | ---: | ---: |
| Binary or image size (MB) | 3.0 (3.0 to 3.0) | 3.0 (3.0 to 3.0) |
| Start to first accepted connection, empty data (ms) | 13 (13 to 20) | 22 (16 to 24) |
| RabbitMQ's own reported start time (ms) | n/a | n/a |
| Start on the data left by the runs (ms) | 22 (22 to 27) | 24 (15 to 28) |
| Stop after the runs, SIGTERM to exit (ms) | 48 (46 to 50) | 12 (4 to 46) |
| Data on disk after the runs, apparent (MiB) | 16.2 (16.2 to 16.2) | 16.2 (16.2 to 16.2) |
| Data on disk after the runs, allocated (MiB) | 16.2 (16.2 to 16.2) | 16.3 (16.3 to 16.3) |

Arteria binary started directly (no systemd-run), empty data dir, 5 times: median 4.5 ms, min 4.2, max 5.2; RSS at that moment 4.6 MiB.

### idle-start: idle 2 s

| Metric | arteria-interval | arteria-cluster |
| --- | ---: | ---: |
| Broker CPU, average cores | 0.0000 (0.0000 to 0.0000) | 0.0000 (0.0000 to 0.0000) |
| RSS (MiB) | 4.6 (4.6 to 4.6) | 18.1 (18.1 to 18.1) |
| Threads | 1 (1 to 1) | 4 (4 to 4) |
| Broker write_bytes (KiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |

### mixed-warmup: publish+consume

800 mixed messages, bodies averaging 397 B, 2 publisher(s) x 256 unconfirmed, 4 consumers

| Metric | arteria-interval | arteria-cluster |
| --- | ---: | ---: |
| Published msg/s | 95,250 (49,446 to 98,692) | 126,133 (110,634 to 131,385) |
| Confirm latency p50 (ms) | 1.71 (1.63 to 1.80) | 1.46 (1.11 to 1.69) |
| Confirm latency p99 (ms) | 4.23 (4.01 to 5.22) | 3.39 (3.05 to 3.66) |
| Confirm latency p99.9 (ms) | 4.23 (4.02 to 5.98) | 3.39 (3.06 to 3.66) |
| Consumed msg/s | 95,117 (48,923 to 98,805) | 126,115 (110,141 to 130,166) |
| Wall time (s) | 0.01 (0.01 to 0.02) | 0.01 (0.01 to 0.01) |
| Broker CPU (s) | 0.00 (0.00 to 0.01) | 0.00 (0.00 to 0.00) |
| Broker CPU, average cores | 0.00 (0.00 to 1.11) | 0.00 (0.00 to 0.00) |
| Broker CPU-s per 100k msgs | 0.00 (0.00 to 1.25) | 0.00 (0.00 to 0.00) |
| RSS before (MiB) | 4.8 (4.8 to 4.8) | 18.5 (18.5 to 18.6) |
| RSS peak (MiB) | 5.8 (5.8 to 6.0) | 20.5 (20.2 to 20.8) |
| RSS at end (MiB) | 5.8 (5.8 to 6.0) | 20.5 (20.2 to 20.8) |
| RSS after the settle pause (MiB) | 5.8 (5.8 to 6.1) | 20.5 (20.2 to 20.8) |
| Broker read_bytes (MiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |
| Broker write_bytes per msg | 860 (794 to 881) | 860 (840 to 881) |
| cgroup block writes per msg | 159 (87 to 179) | 184 (164 to 205) |
| Device flushes (whole disk) | 2 (1 to 2) | 2 (2 to 2) |
| Bench client CPU (s) | 0.03 (0.02 to 0.06) | 0.03 (0.03 to 0.04) |

### mixed-steady: publish+consume

3500 mixed messages, bodies averaging 413 B, 2 publisher(s) x 256 unconfirmed, 4 consumers

| Metric | arteria-interval | arteria-cluster |
| --- | ---: | ---: |
| Published msg/s | 500 (500 to 500) | 500 (500 to 500) |
| Confirm latency p50 (ms) | 0.04 (0.04 to 0.04) | 0.06 (0.06 to 0.07) |
| Confirm latency p99 (ms) | 1.08 (0.95 to 1.10) | 1.17 (1.16 to 1.19) |
| Confirm latency p99.9 (ms) | 1.25 (1.24 to 1.28) | 2.09 (1.42 to 2.16) |
| Consumed msg/s | 500 (500 to 500) | 500 (500 to 500) |
| Wall time (s) | 7.00 (7.00 to 7.00) | 7.00 (7.00 to 7.00) |
| Broker CPU (s) | 0.19 (0.18 to 0.19) | 0.37 (0.37 to 0.41) |
| Broker CPU, average cores | 0.03 (0.03 to 0.03) | 0.05 (0.05 to 0.06) |
| Broker CPU-s per 100k msgs | 5.43 (5.14 to 5.43) | 10.57 (10.57 to 11.71) |
| RSS before (MiB) | 5.8 (5.8 to 6.1) | 20.5 (20.2 to 20.8) |
| RSS peak (MiB) | 6.6 (6.6 to 6.9) | 21.6 (21.3 to 21.9) |
| RSS at end (MiB) | 6.6 (6.6 to 6.9) | 21.6 (21.3 to 21.9) |
| RSS after the settle pause (MiB) | 6.6 (6.6 to 6.9) | 21.6 (21.3 to 21.9) |
| Broker read_bytes (MiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |
| Broker write_bytes per msg | 3,777 (3,476 to 3,782) | 8,070 (7,905 to 8,279) |
| cgroup block writes per msg | 3,882 (3,576 to 3,936) | 8,358 (8,194 to 8,611) |
| Device flushes (whole disk) | 111 (108 to 162) | 302 (295 to 331) |
| Bench client CPU (s) | 1.02 (1.01 to 1.25) | 1.08 (1.07 to 1.09) |

### mixed-burst: publish+consume

10000 mixed messages, bodies averaging 398 B, 2 publisher(s) x 256 unconfirmed, 4 consumers

| Metric | arteria-interval | arteria-cluster |
| --- | ---: | ---: |
| Published msg/s | 143,873 (135,800 to 144,142) | 176,606 (164,019 to 184,806) |
| Confirm latency p50 (ms) | 1.65 (1.64 to 1.66) | 1.27 (1.24 to 1.34) |
| Confirm latency p99 (ms) | 3.25 (3.05 to 5.03) | 2.90 (2.81 to 9.53) |
| Confirm latency p99.9 (ms) | 3.29 (3.06 to 6.10) | 3.57 (3.44 to 9.60) |
| Consumed msg/s | 143,360 (135,794 to 143,742) | 176,476 (164,038 to 184,796) |
| Wall time (s) | 0.07 (0.07 to 0.07) | 0.06 (0.05 to 0.06) |
| Broker CPU (s) | 0.07 (0.07 to 0.07) | 0.12 (0.12 to 0.13) |
| Broker CPU, average cores | 1.00 (0.95 to 1.01) | 2.13 (2.11 to 2.22) |
| Broker CPU-s per 100k msgs | 0.70 (0.70 to 0.70) | 1.20 (1.20 to 1.30) |
| RSS before (MiB) | 6.6 (6.6 to 6.9) | 21.6 (21.3 to 21.9) |
| RSS peak (MiB) | 10.0 (9.9 to 10.3) | 25.5 (25.5 to 25.6) |
| RSS at end (MiB) | 10.0 (9.9 to 10.3) | 25.5 (25.5 to 25.6) |
| RSS after the settle pause (MiB) | 10.0 (9.9 to 10.3) | 25.5 (25.5 to 25.6) |
| Broker read_bytes (MiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |
| Broker write_bytes per msg | 715 (705 to 715) | 709 (708 to 718) |
| cgroup block writes per msg | 46 (36 to 48) | 14 (12 to 52) |
| Device flushes (whole disk) | 2 (2 to 2) | 2 (1 to 7) |
| Bench client CPU (s) | 0.27 (0.27 to 0.31) | 0.38 (0.35 to 0.40) |

### mixed-backlog: publish+consume

10000 mixed messages, bodies averaging 398 B, 2 publisher(s) x 256 unconfirmed, 2 consumers

| Metric | arteria-interval | arteria-cluster |
| --- | ---: | ---: |
| Published msg/s | 212,873 (210,830 to 218,939) | 208,369 (205,586 to 215,865) |
| Confirm latency p50 (ms) | 1.12 (1.08 to 1.12) | 1.10 (1.07 to 1.12) |
| Confirm latency p99 (ms) | 2.25 (2.22 to 2.56) | 2.35 (2.34 to 2.78) |
| Confirm latency p99.9 (ms) | 2.54 (2.43 to 2.61) | 2.84 (2.81 to 3.01) |
| Consumed msg/s | 212,624 (210,825 to 218,933) | 208,791 (205,562 to 215,963) |
| Wall time (s) | 0.05 (0.05 to 0.05) | 0.05 (0.05 to 0.05) |
| Broker CPU (s) | 0.05 (0.04 to 0.05) | 0.09 (0.08 to 0.10) |
| Broker CPU, average cores | 1.04 (0.87 to 1.06) | 1.84 (1.70 to 2.04) |
| Broker CPU-s per 100k msgs | 0.50 (0.40 to 0.50) | 0.90 (0.80 to 1.00) |
| RSS before (MiB) | 10.0 (9.9 to 10.3) | 25.5 (25.5 to 25.6) |
| RSS peak (MiB) | 12.5 (12.2 to 12.6) | 28.1 (28.1 to 28.2) |
| RSS at end (MiB) | 12.5 (12.2 to 12.6) | 28.1 (28.1 to 28.2) |
| RSS after the settle pause (MiB) | 12.5 (12.2 to 12.6) | 28.1 (28.1 to 28.2) |
| Broker read_bytes (MiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |
| Broker write_bytes per msg | 685 (682 to 686) | 688 (685 to 688) |
| cgroup block writes per msg | 13 (7 to 13) | 12 (12 to 14) |
| Device flushes (whole disk) | 1 (1 to 1) | 1 (1 to 1) |
| Bench client CPU (s) | 0.20 (0.19 to 0.20) | 0.23 (0.22 to 0.23) |

### mixed-backlog: drain

5000 mixed messages, bodies averaging 398 B, 4 consumers draining the backlog

| Metric | arteria-interval | arteria-cluster |
| --- | ---: | ---: |
| Consumed msg/s | 244,545 (237,066 to 258,078) | 227,942 (227,890 to 233,289) |
| Wall time (s) | 0.02 (0.02 to 0.02) | 0.02 (0.02 to 0.02) |
| Broker CPU (s) | 0.03 (0.02 to 0.03) | 0.04 (0.04 to 0.06) |
| Broker CPU, average cores | 1.30 (1.05 to 1.43) | 1.82 (1.82 to 2.73) |
| Broker CPU-s per 100k msgs | 0.60 (0.40 to 0.60) | 0.80 (0.80 to 1.20) |
| RSS before (MiB) | 12.5 (12.2 to 12.6) | 28.1 (28.1 to 28.2) |
| RSS peak (MiB) | 14.0 (13.9 to 14.1) | 31.6 (31.6 to 31.8) |
| RSS at end (MiB) | 14.0 (13.9 to 14.1) | 31.6 (31.6 to 31.8) |
| RSS after the settle pause (MiB) | 14.0 (13.9 to 14.1) | 31.6 (31.6 to 31.8) |
| Broker read_bytes (MiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |
| Broker write_bytes per msg | 38 (37 to 39) | 38 (38 to 38) |
| cgroup block writes per msg | 0 (0 to 0) | 0 (0 to 0) |
| Device flushes (whole disk) | 0 (0 to 0) | 0 (0 to 0) |
| Bench client CPU (s) | 0.12 (0.10 to 0.12) | 0.12 (0.11 to 0.12) |

### idle-after: idle 2 s

| Metric | arteria-interval | arteria-cluster |
| --- | ---: | ---: |
| Broker CPU, average cores | 0.0000 (0.0000 to 0.0000) | 0.0000 (0.0000 to 0.0050) |
| RSS (MiB) | 14.0 (13.9 to 14.1) | 31.6 (31.6 to 31.8) |
| Threads | 8 (8 to 8) | 11 (11 to 11) |
| Broker write_bytes (KiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |

### idle-restarted: idle 2 s

| Metric | arteria-interval | arteria-cluster |
| --- | ---: | ---: |
| Broker CPU, average cores | 0.0000 (0.0000 to 0.0000) | 0.0000 (0.0000 to 0.0000) |
| RSS (MiB) | 19.5 (19.5 to 19.5) | 33.0 (32.8 to 33.1) |
| Threads | 1 (1 to 1) | 4 (4 to 4) |
| Broker write_bytes (KiB) | 0.0 (0.0 to 0.0) | 0.0 (0.0 to 0.0) |

