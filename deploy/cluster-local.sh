#!/bin/sh
# Starts a three-node Arteria cluster on this machine for development (docs/cluster.md).
#
#   deploy/cluster-local.sh [DIR]     # configs, data and logs in DIR (default /tmp/arteria-cluster)
#
# Nodes a, b and c listen on 127.0.0.1:5690-5692 (admin 5790-5792). Clients use the token
# "secret", which may consume works-app and live-*; `arteria ctl` uses "admin-secret". Stop them
# with: kill $(cat DIR/*.pid)
set -eu

bin=${ARTERIA:-./arteria}
dir=${1:-/tmp/arteria-cluster}
peer_token=${ARTERIA_CLUSTER_TOKEN:-cluster-secret}

[ -x "$bin" ] || { echo "build the broker first: blood build arteria.main -o arteria" >&2; exit 1; }
mkdir -p "$dir"
peer_sha=$("$bin" hash-token "$peer_token")

i=0
for id in a b c; do
  cat > "$dir/$id.toml" <<EOF
listen = "127.0.0.1:569$i"
admin_listen = "127.0.0.1:579$i"
data_dir = "$dir/data-$id"

[[token]]
name = "works-app"
sha256 = "2bb80d537b1da3e38bd30361aa855686bde0eacd7162fef6a25fe97bf527a25b"   # "secret"
publish = ["*"]
consume = ["works-app", "live-*"]
declare = true

[[token]]
name = "admin"
sha256 = "16175223c8ddce5ace0493c948569c211b03c4c6bb3d3e484434999448cffe01"   # "admin-secret"
admin = true

[[token]]
name = "cluster"
sha256 = "$peer_sha"
peer = true

[cluster]
node = "$id"

[[cluster.nodes]]
id = "a"
addr = "127.0.0.1:5690"
admin = "127.0.0.1:5790"

[[cluster.nodes]]
id = "b"
addr = "127.0.0.1:5691"
admin = "127.0.0.1:5791"

[[cluster.nodes]]
id = "c"
addr = "127.0.0.1:5692"
admin = "127.0.0.1:5792"
EOF
  ARTERIA_CLUSTER_TOKEN=$peer_token nohup "$bin" serve "$dir/$id.toml" > "$dir/$id.log" 2>&1 &
  echo $! > "$dir/$id.pid"
  i=$((i + 1))
done

echo "nodes a, b, c on 127.0.0.1:5690-5692; logs in $dir/*.log"
echo "status: ARTERIA_ADMIN=127.0.0.1:5790,127.0.0.1:5791,127.0.0.1:5792 ARTERIA_ADMIN_TOKEN=admin-secret $bin ctl cluster"
echo "stop:   kill \$(cat $dir/*.pid)"
