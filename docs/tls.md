# TLS boundary for deployments

Arteria speaks plaintext TCP on its client/peer port (`5680`) and plaintext HTTP/1.1 on its admin
port (`5681`). Native TLS is not built in: Blood's `pkg/tls` is pre-alpha and unaudited, and
`pkg/tls.openssl` is not wired into the broker. This matches the decision in
[`plan.md`](plan.md): do not expose the ports directly on the internet, and put a TLS terminator
in front when traffic crosses hosts or an untrusted network (the AWS MSK TCP/SSL boundary this
deployment replaces).

## Recommended layout on AWS

Keep Arteria listening on a private address or loopback in the same host/container/pod as the
terminator:

```toml
listen = "127.0.0.1:5681"          # terminator -> broker, never public
admin_listen = "127.0.0.1:5682"    # local only unless admin is terminated too
data_dir = "/data"                 # EBS gp3, never EFS
```

- **Server-side terminator:** Envoy or stunnel listens on the public/private `5680` port with
  TLS 1.2/1.3 and forwards cleartext to `127.0.0.1:5681`. Use certificates from ACM/private CA or
  mounted certbot/ACM export files. Clients that speak TLS directly (for example a future
  managed client or an application load balancer front end) connect here.
- **Plaintext clients (`arteria.client` in Blood, `Arteria.Client`/`Arteria.Wolverine` in F#, `Arteria.Client.CSharp`/`Arteria.Wolverine.CSharp` in C#):**
  these clients currently open plain TCP. Pair each client host with a local stunnel client (or
  run the application behind Envoy whose upstream is the server terminator), or put the
  hosts in the same VPC on a WireGuard/IPsec mesh. The client sees `127.0.0.1:5680`; TLS ends at
  the client sidecar and the server terminator.
- **Admin port:** keep it on loopback and use SSH tunneling, or put a separate stunnel/Envoy
  listener in front of it with mTLS or source-IP restrictions. `/api/*` still requires an admin
  bearer token; `/health`, `/ready` and `/metrics` are open, so do not publish them unauthenticated.
- **Peer links:** peer links share the client port and have no TLS. Keep nodes on a private
  network / WireGuard mesh, or run a per-node stunnel pair (one certificate per node) and point
  `[cluster.nodes] addr` at the local stunnel listeners.

## stunnel example

Server side (`server.conf`), listening for TLS on `0.0.0.0:5680` and forwarding to the broker on
`127.0.0.1:5681`:

```ini
foreground = yes
pid = ""
[https]
accept = 0.0.0.0:5680
connect = 127.0.0.1:5681
cert = /etc/arteria/tls/server.crt
key = /etc/arteria/tls/server.key
sslVersionMin = TLSv1.2
```

Client side (`client.conf`), accepting plaintext from the local app on `127.0.0.1:5680` and
connecting over TLS to the broker node:

```ini
foreground = yes
pid = ""
[arteria]
client = yes
accept = 127.0.0.1:5680
connect = arteria-1.internal:5680
verifyChain = yes
CAfile = /etc/arteria/tls/ca.crt
checkHost = arteria-1.internal
sslVersionMin = TLSv1.2
```

## Envoy example

Envoy can terminate TLS for clients that speak TLS directly and proxy to the local broker:

```yaml
static_resources:
  listeners:
    - name: arteria_tls
      address: { socket_address: { address: 0.0.0.0, port_value: 5680 } }
      filter_chains:
        - transport_socket:
            name: envoy.transport_sockets.tls
            typed_config:
              "@type": type.googleapis.com/envoy.extensions.transport_sockets.tls.v3.DownstreamTlsContext
              common_tls_context:
                tls_certificates:
                  - certificate_chain: { filename: /etc/arteria/tls/server.crt }
                    private_key: { filename: /etc/arteria/tls/server.key }
                validation_context:
                  trusted_ca: { filename: /etc/arteria/tls/ca.crt }  # for client mTLS, optional
          filters:
            - name: envoy.filters.network.tcp_proxy
              typed_config:
                "@type": type.googleapis.com/envoy.extensions.filters.network.tcp_proxy.v3.TcpProxy
                stat_prefix: arteria_tls
                cluster: arteria_local
  clusters:
    - name: arteria_local
      type: STATIC
      load_assignment:
        cluster_name: arteria_local
        endpoints:
          - lb_endpoints:
              - endpoint:
                  address: { socket_address: { address: 127.0.0.1, port_value: 5681 } }
```

For admin TLS, add a second listener on `5681` with its own certificate and upstream
`127.0.0.1:5682`, and keep the plain admin port bound to loopback.

## Migration check

1. Start the terminator on the host and verify `/ready` through the admin listener (or
   `openssl s_client -connect arteria-1:5680` on the client port) before switching clients.
2. Confirm the broker's `listen` is not reachable from public subnets (security group only allows
   the terminator/local host).
3. For a spike on native TLS, evaluate `pkg/tls.openssl` in a branch and treat it as experimental
   until Blood marks TLS audited; do not block the AWS deployment on it.
