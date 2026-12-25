# Arteria

Self-hosted message broker, lighter than RabbitMQ. The broker and the Blood client are written in Blood; the .NET client is F#. Plan: `docs/plan.md`. Protocol: `docs/protocol.md`. Commands: `README.md`.

- **Blood:** read `.kiro/skills/blood/SKILL.md` before touching a `.blood` file (imported from `~/Projects/blood/skills/blood`, toolchain `0.0.23`). Deeper rules: `references/{language,traps,errors}.md`. The TCP server recipe is `examples/kqueue_server.blood`.
- **Packages:** `wire/` (`arteria.wire`, codec, no capabilities), `broker/` (`arteria`, entry `arteria.main`; `broker/store/` is `arteria.store`, the segment logs; `broker/subs/` is `arteria.subs`, delivery state and its journal; `broker/cluster/` is `arteria.cluster`, the socket-free cluster router (`docs/cluster.md`), tested as a whole cluster in one process; `broker/fsio.blood` holds raw-descriptor file helpers; `broker/core.blood` is the broker without sockets, tested in `core_tests.blood`; `admin.blood`, `manage.blood` and `ctl.blood` are the admin API and `arteria ctl`). Storage tests run on `std.sim.SimDisk` with `std.sim.Env.disk_crash()`; keep a crash test for every durability rule. Delivery logic changes must keep `broker/subs/sub_property_tests.blood` and `audit` in `sub.blood` passing. Keep protocol logic socket-free (`broker/session.blood`) so tests drive it with bytes and a clock value; `broker/server.blood` only moves bytes.
- **Inner loop:** `blood test path/file_tests.blood`. **Finish gate:** `blood check` and `blood lint` (plus `blood build arteria.main` for the binary).
- **Protocol changes** touch `docs/protocol.md`, `wire/`, `client/dotnet/Arteria.Client/Wire.fs` and the golden frames in `testdata/frames/` in the same commit.
- **.NET:** F#, `net10.0`, NUnit, 2-space indentation, same style as `~/Projects/works`. `cd client/dotnet && dotnet test`.
- **Live tests** (`live:` prefix) run only with `ARTERIA_TEST=host:port` set (`ARTERIA_TEST_CLUSTER=host:port,...` for the cluster one); see `README.md` for the config they need.
- **Config keys** live in `broker/config.blood` and `deploy/arteria.toml`; change both together.
- **First consumer:** `~/Projects/works` (`Works.App`, `Works.App.Accounting`, and the Blood rewrite in `works/blood`, whose `works.events` package is the integration point).
