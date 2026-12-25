# Arteria

A small self-hosted message broker: one binary, at-least-once delivery, retries and dead letters, fanout to subscriptions and competing consumers inside each. Design: `docs/plan.md`. Wire protocol: `docs/protocol.md`.

Status: phases 0 to 3 and most of 5. The broker runs: declare topics and subscriptions, publish with confirms after fsync, consume with credit, ack, nack with retry and dead letters, ordered and shared subscriptions, token permissions and clean shutdown. The F# client and a Wolverine transport work against it (`client/dotnet/README.md`). Operations: structured logs, Prometheus metrics, an admin API with `arteria ctl` (status, peek, dead letter redrive and purge, snapshots) and a container image. Works (`~/Projects/works`) uses it for its integration events. Not done: the Blood client (phase 4).

| Path | What |
| --- | --- |
| `wire/` | Blood package `arteria.wire`: frame codec |
| `broker/` | Blood package `arteria`: the broker binary |
| `deploy/arteria.toml` | Example config with every key and its default |
| `deploy/Containerfile`, `deploy/container.toml` | Container image and its config |
| `client/dotnet/` | F# client `Arteria.Client`, Wolverine transport `Arteria.Wolverine`, and their tests |
| `testdata/frames/` | Golden frames every codec must match byte for byte |

## Run

```sh
blood build arteria.main -o arteria
./arteria hash-token "$TOKEN"        # the sha256 for a [[token]] in arteria.toml
./arteria serve deploy/arteria.toml  # or $ARTERIA_CONFIG, else ./arteria.toml
```

`deploy/arteria.toml` lists every setting with its default. Without a `[[token]]`, every client is refused. There is no TLS yet; listen on localhost or a private network. SIGTERM or SIGINT stops the broker cleanly.

## Operate

The broker logs one logfmt line per event on stderr (`ts=... level=info msg="client connected" conn=1 name=works-app`): connections, refused clients, declares, dead letters, retention, snapshots and failures it survives.

The admin HTTP server (`admin_listen`, default `127.0.0.1:5681`) serves `/health`, `/ready` and `/metrics` (Prometheus text) to anyone, and `/api/*` to tokens with `admin = true`. `arteria ctl` uses it:

```sh
export ARTERIA_ADMIN=127.0.0.1:5681 ARTERIA_ADMIN_TOKEN=<admin token>
arteria ctl status                          # topics; subscriptions with lag, in flight, retrying, consumers, dead letters
arteria ctl peek PaymentConfirmed --count 5
arteria ctl dlq works-accounting            # pending dead letters with x-reason, x-attempts, x-topic
arteria ctl redrive works-accounting        # back to that subscription only (or --offset N for one)
arteria ctl purge works-accounting          # drop pending dead letters
arteria ctl snapshot                        # copy data_dir to backup_dir/arteria-<ms>, consistent
```

Container (the binary is built on the host; see the comments in `deploy/Containerfile` for the glibc it needs):

```sh
blood build arteria.main -o deploy/arteria
podman build -t arteria -f deploy/Containerfile deploy
podman run -d --name some-arteria -p 5680:5680 -p 127.0.0.1:5681:5681 -v arteria-data:/data \
  -v ./arteria.toml:/etc/arteria/arteria.toml:ro arteria
```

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
