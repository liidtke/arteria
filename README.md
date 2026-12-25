# Arteria

A small self-hosted message broker: one binary, at-least-once delivery, retries and dead letters, fanout to subscriptions and competing consumers inside each. Design: `docs/plan.md`. Wire protocol: `docs/protocol.md`.

Status: phases 0 to 3 and most of 5. The broker runs: declare topics and subscriptions, publish with confirms after fsync, consume with credit, ack, nack with retry and dead letters, ordered and shared subscriptions, token permissions and clean shutdown. The F# client and a Wolverine transport work against it (`client/dotnet/README.md`). Not done: the Blood client (phase 4), wiring Works to Arteria, and the admin API (phase 6).

| Path | What |
| --- | --- |
| `wire/` | Blood package `arteria.wire`: frame codec |
| `broker/` | Blood package `arteria`: the broker binary |
| `deploy/arteria.toml` | Example config with every key and its default |
| `client/dotnet/` | F# client `Arteria.Client`, Wolverine transport `Arteria.Wolverine`, and their tests |
| `testdata/frames/` | Golden frames every codec must match byte for byte |

## Run

```sh
blood build arteria.main -o arteria
./arteria hash-token "$TOKEN"        # the sha256 for a [[token]] in arteria.toml
./arteria serve deploy/arteria.toml  # or $ARTERIA_CONFIG, else ./arteria.toml
```

`deploy/arteria.toml` lists every setting with its default. Without a `[[token]]`, every client is refused. There is no TLS yet; listen on localhost or a private network. SIGTERM or SIGINT stops the broker cleanly.

## Test

```sh
blood test                                   # wire and broker
cd client/dotnet && dotnet test              # F# client
```

Live tests run only when `ARTERIA_TEST` points at a running broker, with `ARTERIA_TEST_TOKEN` (default `secret`, the token in `deploy/arteria.toml`). The end-to-end test needs that token to consume `live-*`:

```sh
sed 's/consume = \["works-app"\]/consume = ["works-app", "live-*"]/' deploy/arteria.toml > /tmp/arteria.toml
./arteria serve /tmp/arteria.toml &
ARTERIA_TEST=127.0.0.1:5680 blood test broker/live_tests.blood
ARTERIA_TEST=127.0.0.1:5680 dotnet test client/dotnet
```

After a deliberate protocol change, rewrite the golden frames with `ARTERIA_WRITE_GOLDEN=1 blood test wire/ -k golden`, then update the F# samples in `client/dotnet/Arteria.Client.Tests/WireTests.fs`.
