#!/usr/bin/env bash
# Runs the Arteria vs RabbitMQ benchmark end to end and cleans up after itself.
#
#   bench/run.sh                         # full run: arteria, arteria-interval, rabbitmq-classic
#   bench/run.sh --scale 0.05            # smoke run with 5% of the messages
#   bench/run.sh --runs 3                # repeat the whole sequence, tables show medians
#   bench/run.sh --brokers arteria       # one broker only
#   bench/run.sh --suite mixed --scale 0.25 --idle 2 --settle 1000   # about 1 minute
#   bench/run.sh --suite mixed           # mixed-size messages on several topics (default: all; or synthetic)
#
# Results go to bench/results/ (results.json, phases.csv, tables.md, samples-*.csv).
# Data lives in $ARTERIA_BENCH_DATA (default ~/.cache/arteria-bench/data), which must not be
# on tmpfs. The broker binary is $ARTERIA_BIN (default ~/.cache/arteria-bench/arteria).
set -euo pipefail

here="$(cd "$(dirname "$0")" && pwd)"
cache="$HOME/.cache/arteria-bench"
data="${ARTERIA_BENCH_DATA:-$cache/data}"
bin="${ARTERIA_BIN:-$cache/arteria}"
build="$cache/build"

cleanup() {
  # Only what this benchmark creates: its own container, volume, scopes and data directory.
  podman rm -f arteria-bench-rabbit >/dev/null 2>&1 || true
  podman volume rm -f arteria-bench-rabbit-data >/dev/null 2>&1 || true
  for unit in $(systemctl --user list-units --type=scope --plain --no-legend 'arteria-bench-*' 2>/dev/null | awk '{print $1}'); do
    systemctl --user kill --signal=SIGTERM "$unit" >/dev/null 2>&1 || true
  done
  pkill -TERM -f "^$bin serve $data/" 2>/dev/null || true
  sleep 1
  rm -rf "$data"
}
trap cleanup EXIT

[ -x "$bin" ] || { echo "no broker binary at $bin" >&2; exit 1; }

# --artifacts-path keeps bin/ and obj/ of the referenced Arteria.Client out of client/.
dotnet build "$here/Bench/Bench.fsproj" -c Release --artifacts-path "$build" -v quiet -nologo

cd "$here"
"$build/bin/Bench/release/Bench" --binary "$bin" --data "$data" --bench-dir "$here" "$@"
