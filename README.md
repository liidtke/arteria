# Arteria

A small self-hosted message broker: one binary, at-least-once delivery, retries and dead letters, fanout to subscriptions and competing consumers inside each. Design: `docs/plan.md`. Wire protocol: `docs/protocol.md`.

Status: phases 0 to 2. The broker accepts connections, authenticates `HELLO`, answers `PING`, pings idle clients and closes dead ones. The storage layer (`broker/store/`) and the subscription delivery state (`broker/subs/`) are done and tested but not wired to the protocol yet; publishing and consuming over the wire come in phase 3.

| Path | What |
| --- | --- |
| `wire/` | Blood package `arteria.wire`: frame codec |
| `broker/` | Blood package `arteria`: the broker binary |
| `client/dotnet/` | F# client `Arteria.Client` and its tests |
| `testdata/frames/` | Golden frames every codec must match byte for byte |

## Run

```sh
blood build arteria.main -o arteria
./arteria hash-token "$TOKEN"                     # prints the digest to configure
ARTERIA_TOKENS=<digest>[,<digest>...] ./arteria serve
```

| Variable | Default | |
| --- | --- | --- |
| `ARTERIA_ADDR` | `127.0.0.1` | IPv4 address to listen on |
| `ARTERIA_PORT` | `5680` | |
| `ARTERIA_TOKENS` | none | comma-separated SHA-256 digests; with none, every client is refused |

There is no TLS yet; listen on localhost or a private network.

## Test

```sh
blood test                                   # wire and broker
cd client/dotnet && dotnet test              # F# client
```

Live tests run only when `ARTERIA_TEST` points at a running broker (`127.0.0.1:5680`), with `ARTERIA_TEST_TOKEN` (default `secret`):

```sh
ARTERIA_TOKENS=$(./arteria hash-token secret) ./arteria serve &
ARTERIA_TEST=127.0.0.1:5680 blood test broker/live_tests.blood
ARTERIA_TEST=127.0.0.1:5680 dotnet test client/dotnet
```

After a deliberate protocol change, rewrite the golden frames with `ARTERIA_WRITE_GOLDEN=1 blood test wire/ -k golden`, then update the F# samples in `client/dotnet/Arteria.Client.Tests/WireTests.fs`.
