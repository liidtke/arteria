#!/usr/bin/env bash
# Runs the Arteria vs RabbitMQ/Kafka benchmark end to end and cleans up after itself.
#
#   bench/run.sh                         # full run: arteria, arteria-interval, rabbitmq-classic
#   bench/run.sh --scale 0.05            # smoke run with 5% of the messages
#   bench/run.sh --runs 3                # repeat the whole sequence, tables show medians
#   bench/run.sh --brokers arteria       # one broker only (arteria, arteria-interval, arteria-cluster, rabbitmq-classic, kafka, kafka-cluster)
#   bench/run.sh --brokers arteria,arteria-interval,kafka --results results/kafka-6cpu-2g
#   bench/run.sh --brokers arteria-cluster,kafka-cluster \
#     --cluster-drives /home/me/data,/media/Backup/podman-volume,/media/Storage/arteria-bench \
#     --results results/cluster-3-drives
#   bench/run.sh --suite mixed --scale 0.25 --idle 2 --settle 1000   # about 1 minute per broker
#   bench/run.sh --suite mixed           # mixed-size messages on several topics (default: all; or synthetic)
#   bench/run.sh --cpus 6 --memory-mb 2048   # limit each broker/node cgroup (defaults: 6 CPUs, 2048 MiB)
#   bench/run.sh --cpus 0 --memory-mb 0      # no limits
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

cluster_drives=()
for ((i=1; i<=$#; i++)); do
  if [[ "${!i}" == "--cluster-drives" ]]; then
    j=$((i + 1))
    if [[ $j -le $# ]]; then
      IFS=',' read -ra cluster_drives <<< "${!j}"
    fi
  fi
done

cleanup() {
  # Only what this benchmark creates: its own container, volume, scopes and data directory.
  podman rm -f arteria-bench-rabbit >/dev/null 2>&1 || true
  podman volume rm -f arteria-bench-rabbit-data >/dev/null 2>&1 || true
  podman rm -f arteria-bench-kafka >/dev/null 2>&1 || true
  podman volume rm -f arteria-bench-kafka-data >/dev/null 2>&1 || true
  podman rm -f arteria-bench-kafka-1 arteria-bench-kafka-2 arteria-bench-kafka-3 >/dev/null 2>&1 || true
  for unit in $(systemctl --user list-units --type=scope --plain --no-legend 'arteria-bench-*' 2>/dev/null | awk '{print $1}'); do
    systemctl --user kill --signal=SIGTERM "$unit" >/dev/null 2>&1 || true
  done
  pkill -TERM -f "^$bin serve $data/" 2>/dev/null || true
  sleep 1
  for root in "${cluster_drives[@]:-}"; do
    podman unshare rm -rf "$root/arteria-cluster" "$root/kafka-cluster" >/dev/null 2>&1 || true
  done
  podman unshare rm -rf "$data" >/dev/null 2>&1 || rm -rf "$data" || true
}
trap cleanup EXIT

[ -x "$bin" ] || { echo "no broker binary at $bin" >&2; exit 1; }

# --artifacts-path keeps bin/ and obj/ of the referenced Arteria.Client out of client/.
dotnet build "$here/Bench/Bench.fsproj" -c Release --artifacts-path "$build" -v quiet -nologo

cd "$here"
"$build/bin/Bench/release/Bench" --binary "$bin" --data "$data" --bench-dir "$here" "$@"
