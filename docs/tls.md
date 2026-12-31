# Native TLS and deployment boundaries

Arteria can serve plaintext TCP on its client/peer port (`5680`) and plaintext HTTP/1.1 on its
admin port (`5681`), or enable native TLS 1.3 on either listener. Native TLS uses Blood's
`pkg/tls` and `pkg/tls/io`; **Blood TLS is early pre-alpha and unaudited**, so treat it as
experimental and keep a terminator or private network in front of production deployments.

The broker verifies server certificates on outgoing connections: Blood and .NET clients check
the certificate chain, validity and `subjectAltName` against the server name, and cluster peer
links do the same against the node's `addr` host.

## Native TLS on the broker

Add a `[tls]` table to `arteria.toml` to enable TLS on the client/peer listener and on outgoing
cluster peer links:

```toml
[tls]
cert = "/etc/arteria/tls/server.crt"   # PEM certificate chain, leaf first
key = "/etc/arteria/tls/server.key"    # PEM unencrypted PKCS#8, SEC1 or PKCS#1 private key
ca = "/etc/arteria/tls/ca.crt"         # PEM roots for peer certificates; empty uses system roots
```

`cert` and `key` must be set together. Leave `[tls]` out (or empty) for a plaintext listener.
The same certificate serves inbound clients and cluster peers; its SAN must cover every host or
IP address clients use. The server accepts TLS 1.3 (all three standard cipher suites,
X25519/P-256/P-384) and does not support client certificates; clients and peers authenticate
with their Arteria token in `HELLO`.

Environment overrides: `ARTERIA_TLS_CERT`, `ARTERIA_TLS_KEY`, `ARTERIA_TLS_CA`.

Enable TLS for the admin HTTP listener separately:

```toml
[admin_tls]
cert = "/etc/arteria/tls/admin.crt"
key = "/etc/arteria/tls/admin.key"
```

Environment overrides: `ARTERIA_ADMIN_TLS_CERT`, `ARTERIA_ADMIN_TLS_KEY`. With `[admin_tls]` set,
the container healthcheck (`/health` over plaintext HTTP) and plaintext `arteria ctl`/`tui`
connections will not work; use an HTTPS probe or disable the healthcheck
(`--no-healthcheck`).

## Clients

### Blood client

Set `tls = true` in `arteria.client.Config`; optionally point `tls_ca` at a PEM trust bundle
(empty uses the system trust store) and set `tls_server_name` when the certificate name differs
from the dialed host:

```blood
let cfg = arteria.client.Config {
    nodes: [arteria.client.Address.parse("broker.internal:5680")?],
    name: "works-app",
    token: token,
    tls: true,
    tls_ca: "/etc/arteria/tls/ca.crt",
}
```

A Blood client needs `tls.Unaudited` (or another `tls.Tls` layer) provided at its root:

```blood
provide { std.sys.Host, tls.Unaudited } {
    // connect and use the client
}
```

### F# and C# clients

```fsharp
let connection =
  { ConnectionOptions.Default with
      host = "broker.internal"
      port = 5680
      name = "works-app"
      token = token
      tls = true
      caFile = "/etc/arteria/tls/ca.crt" }   // empty uses the OS trust store
```

```csharp
var connection = new ConnectionOptions
{
    Host = "broker.internal",
    Port = 5680,
    Name = "works-app",
    Token = token,
    Tls = true,
    CaFile = "/etc/arteria/tls/ca.crt",         // empty uses the OS trust store
};
```

Both expose `ServerName`/`serverName` to override the certificate name when it differs from the
host. The .NET clients negotiate TLS 1.3 through `SslStream`.

### `arteria ctl` and `arteria tui`

Use an `https://` admin address and pass the trust bundle when the certificate is not from a
system-trusted CA:

```sh
arteria ctl --admin https://broker.internal:5681 --ca /etc/arteria/tls/ca.crt --token "$TOKEN" status
arteria tui --admin https://broker.internal:5681 --ca /etc/arteria/tls/ca.crt --token "$TOKEN"
```

`--server-name NAME` overrides the certificate name when it differs from the URL host. The same
values can come from `ARTERIA_ADMIN_CA` and `ARTERIA_ADMIN_SERVER_NAME`. Bare `host:port` and
`http://host:port` stay plaintext.

## Clusters

Peer links go over the client port, so setting `[tls]` on every node encrypts client and peer
traffic. Set `ca` to the bundle that signed the nodes' certificates (empty verifies against the
system trust store); node `addr` values are used as the certificate server name, so prefer DNS
names or include the node IP addresses in the certificate SANs. Keep peer links on a private
network when using plaintext.

## Alternative: TLS terminator

Blood TLS is unaudited; a battle-tested terminator remains a valid deployment boundary. Keep
Arteria listening on loopback in the same host/container/pod as the terminator:

```toml
listen = "127.0.0.1:5681"          # terminator -> broker, never public
admin_listen = "127.0.0.1:5682"    # local only unless admin is terminated too
data_dir = "/data"                 # EBS gp3, never EFS
```

- **Server-side terminator:** Envoy or stunnel listens on the public/private `5680` port with
  TLS 1.2/1.3 and forwards cleartext to `127.0.0.1:5681`. Use certificates from ACM/private CA or
  mounted certbot/ACM export files.
- **Clients:** configure clients with plaintext (the default) against the local terminator sidecar
  or, when terminating in Envoy, use its TLS listener; alternatively enable native TLS with a
  trusted certificate if you accept Blood TLS's unaudited status.
- **Admin port:** keep it on loopback and use SSH tunneling, native `[admin_tls]`, or a separate
  stunnel/Envoy listener with mTLS/source-IP restrictions. `/api/*` still requires an admin
  bearer token; `/health`, `/ready` and `/metrics` are open, so do not publish them
  unauthenticated.
- **Peer links:** in plaintext mode keep nodes on a private network / WireGuard mesh, or use
  native `[tls]` with a shared trusted CA.

### stunnel example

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

### Envoy example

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

1. Start the broker with the certificate, key and CA mounted, or start the terminator and verify
   `/ready` through the admin listener before switching clients.
2. Confirm the broker's `listen` is not reachable from public subnets unless it is intentionally
   exposed with native TLS; security groups should only allow the terminator/local host.
3. Check `arteria ctl --admin https://HOST:5681 --ca ca.crt status` (or the plaintext terminator
   path) and exercise one publish/consume with the Blood and .NET clients before rolling out.
