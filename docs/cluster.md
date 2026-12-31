# Plan: Arteria clusters

Status: draft for review. Nothing here is approved yet. `docs/plan.md` decision 4 (single node for v1) still holds; this plan is for after v1.
Date: 2026-12-25
Scope: several Arteria nodes on a private network that act as one broker. A client connects to one node and stays there; the nodes route publishes and gather deliveries between themselves. A client moves to another node only when its node shuts down or the network to it fails.

## 1. Goals

- **Simple to debug and maintain.** Each node is today's single-node broker. No consensus protocol, no replicated state machine, no shared log.
- **Any number of nodes.** Adding a node adds capacity. Nodes coordinate nothing except where each partition prefers to live, which every node computes on its own.
- **Any number of nodes down.** While a client can reach one node, its publishes are stored and confirmed, and it receives every message stored on the nodes that are up.
- **No new dependencies.** Peer links use the client protocol and the `arteria.wire` codec. Placement uses `xxh64`, which the store already uses for keys.
- **Clients stay simple.** A client gets a list of addresses and uses one at a time. The broker's contract with it (confirms, credit, leases, acks) does not change.

What this gives up, by design: a message lives on one node. While that node is down, its stored messages wait for it to come back, and a dead disk loses that node's unconsumed messages as in v1 (section 5 adds an optional mirror for that).

## 2. Approach

Every node owns the partitions that rendezvous hashing assigns to it. The node a client is connected to, its **entry node**, forwards each publish to the partition's owner, or to the next node in that partition's order when the owner cannot be reached. A consumer's subscription on the entry node subscribes on every other node too, and the entry node passes the deliveries through.

| | This plan | Raft, one replicated broker | Raft per partition | Clients connect to every node |
| --- | --- | --- | --- | --- |
| Nodes down it survives | Any number | A minority (1 of 3, 2 of 5) | A minority per partition | Any number |
| Scale out | Yes | No, one leader does all the work | Yes | Yes |
| Confirmed messages on a dead disk | Lost unless mirrored (section 5) | Kept | Kept | Lost unless mirrored |
| New code | Router, peer links, credit split, topology merge | Raft, a deterministic core, snapshot transfer | All of Raft plus credit and deduplication across leaders | Most of the router, twice (F# and Blood) |
| Broker core changes | Small (3.12) | Every input becomes deterministic | Large | None |
| Client changes | Address list | Address list, `Unavailable` | Address list, `Unavailable` | A connection per node, routing, merging |

The Raft options keep every confirmed message through the loss of a disk, but stop accepting publishes once half the nodes are down, and Raft bugs show up only after rare sequences of faults. Clustering in the clients gives the same guarantees as this plan but puts the work in two client libraries instead of one broker. RabbitMQ classic queues in a cluster are the closest RabbitMQ setup: a queue lives on one node and any node accepts clients. They become unavailable with their node; here a partition's new messages move to the next node.

## 3. Design

### 3.1 Nodes and placement

- `[cluster]` in `arteria.toml` names this node's id and lists every node with its id, client address and admin address (3.10). The list is the same file on every node.
- Each topic partition has an **order** of nodes: all nodes sorted by `xxh64("<node id>\n<topic>\n<partition>")`, highest first. The first is the partition's owner, the rest are its fallbacks in turn.
- Node ids, not addresses, go into the hash, so moving a node to a new address moves no partitions. Adding or removing a node changes the owner of about 1/N of the partitions and leaves the others where they are.
- Every node can store any partition. Fallback writes land in the fallback node's own log for that partition.
- Arteria has one topic per message type, so topics with one partition still spread over the nodes.

### 3.2 Publishing

- **Partition:** a keyed message goes to `xxh64(key) % partitions`, as today. In a cluster, an unkeyed message goes to `xxh64(id) % partitions` instead of round-robin, so a resend of the same id takes the same route.
- **Route:** the entry node sends each message to the first node in the partition's order that it can reach: itself, or a peer whose link is up (3.5). The entry node is always in the order, so a publish never fails for lack of a node while the client's own node is up.
- **Store:** the receiving node places the message in its own log with the same partition rule and applies its own deduplication, sync policy and limits. A request that came over a peer link is always handled locally and never forwarded again.
- **Confirm:** the entry node splits a `PUBLISH` by destination, sends each part, and answers the client with one `CONFIRM` holding the outcomes in the original order. A confirm means what it means today, on the node that stored the message.
- **Order:** messages for one partition from one entry node go over the same link in order and are stored in order. When a partition's owner is unreachable, its new messages, keyed ones included, go to the next node. Per-key order then breaks: the fallback node's messages can be delivered while older ones wait on the owner. Order holds again for messages published after the owner is back.
- **Deduplication** is per node, as today: in memory, rebuilt from the node's logs when it restarts. A resend reaches the same node as the first copy as long as the same nodes are reachable, so outbox replays are still recognized. A resend after the first node became unreachable is stored again elsewhere: at-least-once, which handlers already allow.
- **Timeouts:** a peer that does not confirm within `forward_timeout_ms` has its link closed (3.5). Its unconfirmed publishes are routed to the next node in their order and stored there; the original may also have been stored, which is a duplicate, never a loss.

### 3.3 Consuming

- A client's `SUBSCRIBE(subscription, credit)` on the entry node creates a **peer consumer** for it on every node that is up, the entry node included, through its local broker without a socket. Each node runs its subscription state machine (`broker/subs/sub.blood`) on the messages it stores and treats the peer consumer as one more consumer.
- Leases, retries, dead letters, `ordered` partition assignment, `max_attempts` and the property tests stay as they are, per node. A dead letter goes to `$dlq.<subscription>` on the node that held the message.
- The entry node gives the client its own delivery tags and keeps a map from each tag to the node and that node's tag. `ACK`, `NACK` and `EXTEND` go back to the node the delivery came from.
- **Credit:** the client must never hold more unacked deliveries than its credit, as today (`plan.md` 3.3). The F# client runs that many handlers at once and relies on it. The entry node splits the credit across the nodes:
  - A peer consumer starts with a window of 0. A node that has a message ready for a peer consumer with no free window sends `PEER_BLOCKED` once.
  - The entry node gives free credit to blocked nodes, at most a fair share (credit divided by the nodes that are up) at a time, so the first node to ask does not take everything; a node that used its share and still has messages asks again.
  - When no credit is free and a node is blocked, the entry node lowers the window of nodes that left a grant unused for 200 ms, waits for that node's `OK`, then gives the freed credit to the blocked node. TCP keeps frames in order on a link, so every delivery sent before the `OK` has arrived by then. What a node may send counts as the larger of its window and what the client holds from it, and the sum stays within the client's credit.
  - An ack returns credit to the node the delivery came from, so a busy node keeps its window without a round trip per message. When another node waits with no window at all, the acked node gives one back instead, so a credit smaller than the node count still reaches every node.
  - The router's timer moves credit that sits unused while a node waits, and the window of a node whose link closes goes to the others.
  - Cost: after a quiet period, the first message from a node whose window was taken away waits one round trip on the link.
- **Disconnects:** when a client disconnects or unsubscribes, the entry node unsubscribes its peer consumers, and every node releases their leases as failed attempts (`Sub.detach`), as today. When a peer link breaks, the far node does the same for every peer consumer on it. The entry node keeps counting the deliveries the client still holds from that node against the client's credit until the client finishes them; their `ACK`, `NACK` or `EXTEND` answers `UnknownTag`, as after a reconnect today, and the message comes again.
- **Leases:** a node only sends within its window, so a delivery that arrives while the client already holds a full window from that node means the node let a lease run out. The entry node then forgets that consumer's oldest tag from the node, as a single broker frees the credit of an expired lease. Its timer also forgets tags whose lease ended a forward timeout ago.
- **New subscriptions** start at the end of each node's logs when that node learns about them (3.4). Works declares its subscriptions at startup before it publishes, so nothing is missed. The rule to document: messages a node stores before it knows a subscription are not delivered to it, as on one node today.

### 3.4 Topology

- Static topics and subscriptions come from `arteria.toml`, the same file everywhere.
- A client's declare is applied on the entry node, then forwarded to every peer that is up. The client gets `OK` once those answered, or the first `Conflict` one of them returned.
- When a peer link comes up, each side sends the other every topic and subscription in its `topology.json` as declares. Declares are idempotent, so after links have been up between every pair, every node has the union.
- Two nodes that took different declares for one name while they could not see each other report `Conflict` when they meet. Each keeps its own definition; the conflict is logged, counted in `arteria_cluster_conflicts_total` and listed by `arteria ctl cluster status`. An operator fixes it by deleting one definition. With different partition counts the entry node and the owner can disagree about a message's partition; the owner's placement wins, so messages are not lost, but order across those partitions is not kept.

### 3.5 Peer links

- Each node keeps one outbound link to each other node, on the other node's client port. All of its forwarded publishes, declares and peer consumers to that node share the link. A pair of nodes has two links, one each way, so each link has one client side and one broker side as the protocol expects.
- The link opens with `HELLO` carrying the `peer` feature bit and the cluster token. The far node accepts the bit only from a token with `peer = true`; anything else gets `Denied`. ACLs are checked once, on the entry node, against the client's token.
- The link is the only place the `PEER_*` frames (3.11) are allowed.
- Heartbeats on peer links every `peer_heartbeat_ms` (default 1,000); three missed beats, a forward timeout, or a closed socket mark the link down. The node reconnects with backoff from 100 ms to 5 s and routes around the peer meanwhile.
- A peer link has its own in-flight limit, `peer_max_inflight` (default 8,192), since it carries the publishes of many clients.
- Traffic is encrypted when every node sets the same `[tls]` certificate/key pair and a `ca` trust bundle (native TLS 1.3, backed by Blood's unaudited `pkg/tls`); node `addr` hosts are checked against certificate SANs. Without `[tls]`, keep nodes on a private network or a WireGuard mesh ([`tls.md`](tls.md)).

### 3.6 Failures

| Event | What happens |
| --- | --- |
| Entry node stops (`SIGTERM`) | It sends `CLOSE(ShuttingDown)`; clients move to the next address. Its peer consumers end, so other nodes release their leases and redeliver. |
| Entry node crashes or its network fails | Clients see the connection drop and move on. Other nodes see the peer link drop and release leases. Unconfirmed publishes go back through the client's retry or the Works outbox. |
| A peer node is down | Its stored messages wait until it restarts. Its partitions' new messages go to their next node. Everything else carries on. |
| A link between two live nodes fails | From the entry node's side it is the same as the peer being down. |
| Every node but one is down | That node stores all publishes from its clients and delivers what it stores. |
| Every node is down | Clients retry with backoff; the Works outbox keeps messages, as with one node today. |
| Network split | Each side keeps serving its clients. Messages stay where they were stored and are delivered to consumers on each side; after the split heals, consumers on any node get the messages from every node. Topology merges (3.4). |
| A node's disk dies | Its unconsumed messages are lost, as in v1, unless it has a mirror (section 5). |

### 3.7 Membership

- **Add a node:** add it to the list in every `arteria.toml` and restart the nodes one at a time. About 1/N of the partitions get the new node as owner. Nothing moves: messages already stored are delivered from where they are, and retention removes them later.
- **Remove a node:** mark it `drain = true` in every list and restart one at a time. A draining node is never chosen in a partition's order, but peer consumers still read from it. Once `arteria ctl cluster status` shows no lag on it, remove it from the lists.
- During a rolling restart nodes can disagree about owners for a while, so some messages take a fallback route. That changes order and deduplication only for messages published during the change.

### 3.8 Clients

- The F# and Blood clients take a list of addresses and connect to one, starting at a random position so clients spread across nodes.
- A client moves to the next address only when the connection drops, a heartbeat is missed, or the node sends `CLOSE(ShuttingDown)` or `CLOSE(Busy)`. It reconnects with backoff as today and replays its declares and consumers on the new node.
- No other change. Code that uses the clients does not change.

### 3.9 Operations

- Each node keeps its own admin API, metrics and logs; a problem can be found on the node where it happened.
- `arteria ctl` takes a list of admin addresses (`--admin a:5681,b:5681` or `$ARTERIA_ADMIN`). Read commands (`status`, `topics`, `subscriptions`, `dlq`, `peek`) query every node and merge the results, with a node column. Write commands (`redrive`, `purge`) run on every node. `snapshot` runs on each node into its own `backup_dir`.
- `arteria ctl cluster status`: each node's view of its links (up or down, since when, forwarded publishes, peer consumers, in flight), its fallback count and topology conflicts.
- Metrics: `arteria_cluster_link_up{peer}`, `arteria_cluster_forwarded_total{peer}`, `arteria_cluster_fallback_total{peer}` (publishes that skipped an unreachable owner), `arteria_cluster_forward_seconds{peer}`, `arteria_cluster_conflicts_total`.
- `/ready` depends only on the node itself: recovery done and disk limits. A node is ready even when every peer is down.
- Logs: link up and down with the reason, fallbacks starting and ending per peer, topology conflicts. A forwarded request is logged on the far node as coming from `peer:<node>`.

### 3.10 Configuration

```toml
[cluster]
node = "a"                     # this node's id, one of the ids below
peer_heartbeat_ms = 1000
forward_timeout_ms = 5000
peer_max_inflight = 8192

[[cluster.nodes]]
id = "a"
addr = "10.0.0.1:5680"
admin = "10.0.0.1:5681"

[[cluster.nodes]]
id = "b"
addr = "10.0.0.2:5680"
admin = "10.0.0.2:5681"

[[cluster.nodes]]
id = "c"
addr = "10.0.0.3:5680"
admin = "10.0.0.3:5681"
drain = false                  # true: take no new partitions, keep serving what it stores

[[token]]
name = "cluster"
sha256 = "..."                 # from `arteria hash-token`
peer = true
```

- The plain cluster token, which a node sends to its peers, comes from `$ARTERIA_CLUSTER_TOKEN`, never from the file.
- No `[cluster]` table: a single node, exactly as today, including round-robin for unkeyed messages.
- These keys go into `broker/config.blood` and `deploy/arteria.toml` together.

### 3.11 Protocol changes

- Feature bit 0, `peer`, in `HELLO` and `WELCOME`.
- Peer-only frames, accepted only on a link whose `HELLO` set `peer`:

| Kind | Name | Direction | Payload |
| --- | --- | --- | --- |
| `0x40` | `PEER_SUBSCRIBE` | entry -> owner | `consumer u32`, `subscription str`, `credit u32` |
| `0x41` | `PEER_CREDIT` | entry -> owner | `consumer u32`, `credit u32` (replaces the window) |
| `0x42` | `PEER_UNSUBSCRIBE` | entry -> owner | `consumer u32` |
| `0x43` | `PEER_DELIVER` | owner -> entry | `consumer u32`, `Delivery` |
| `0x44` | `PEER_BLOCKED` | owner -> entry | `consumer u32` |

- `consumer` is chosen by the entry node and unique on its link. Tags in `PEER_DELIVER` are unique per link, so `ACK`, `NACK` and `EXTEND` on a peer link stay as they are.
- `PUBLISH`, `CONFIRM`, declares, `PING`, `PONG` and `CLOSE` on peer links are the client frames.
- Clients see no new frame and no new error code.
- In one commit with `docs/protocol.md`, `wire/`, `client/dotnet/Arteria.Client/Wire.fs`, `client/dotnet/Arteria.Client.CSharp/Wire.cs` and golden frames in `testdata/frames/`. The F# codec gets the peer frames for the golden tests only.

### 3.12 Changes to the broker code

- `broker/cluster/router/*.blood` (socket-free like `session.blood`): placement, routing with fallback, splitting and joining `PUBLISH`, the tag map, the credit split, topology merge. Tests drive it with frames, link events and a clock value.
- `broker/core/*.blood`: a consumer is identified by connection and consumer id instead of by connection, so one peer link holds many consumers; `PEER_BLOCKED` comes from the subscription when a consumer has no free window and a message is ready; unkeyed placement by `xxh64(id)` in a cluster.
- `broker/server.blood`: outbound peer connections with reconnect and backoff, in the same poll loop. It still only moves bytes.
- `broker/subs/` and `broker/store/`: no change.

## 4. Testing

- **Router alone** (`broker/cluster/router_tests.blood`): placement, the order of fallbacks, a split `PUBLISH` answered in order, the tag map, conflicts, and the credit split, driven with frames and link events.
- **Credit property test:** random publishes on random nodes, consumers attaching and leaving, acks, links failing and returning. After every step, no client holds more unacked deliveries than its credit, and no node's window for a peer consumer is above what the entry node granted. Planted bugs (moving credit before the `OK`, an ack that returns credit to the wrong node) must make it fail.
- **Whole cluster simulation:** N brokers on `std.sim.SimDisk`, their routers joined by in-memory links that the test drops, delays and splits, clients publishing, consuming, acking, nacking and declaring, nodes crashing with `disk_crash()` and restarting, seeded. Checks after each run:
  - every confirmed message is stored on some node (a lost confirm is a failure);
  - a message is stored twice only after a forward timeout or a lost link;
  - once every link is up and consumers run long enough, every stored message is acked or dead-lettered;
  - keyed messages keep their order while no link fails;
  - after links heal, every node has the same topology, apart from conflicts that were reported;
  - no request is forwarded twice;
  - `audit` passes on every subscription of every node.
- Each check has a test that fails when the code that enforces it is removed, as the storage crash tests do now.
- **Live tests** (`live:`): three nodes in containers. Kill one node, then two, during a publish burst; cut a node off the network; stop a node with `SIGTERM` and check that its clients move; restart a node with an empty disk.
- **Benchmark:** `arteria-cluster` with three nodes, publishers and consumers on different nodes, next to the single node, to measure the cost of the forwarding hop.

## 5. Later: a mirror for a dead disk

Only if losing a disk becomes a real risk. Each node can name a mirror node; it sends each batch of written records and journal changes to the mirror and confirms once the mirror has them under its sync policy. If the mirror is unreachable, the node confirms on its own and reports it on `/ready` and in a metric. When a node's machine is lost, `arteria ctl promote <node>` on its mirror serves the copy as that node. Promotion stays manual: an automatic one would need a majority to agree that the node is gone, which brings back the quorum this plan avoids. This is the warm standby of `plan.md` 3.4, per node.

## 6. Phases

Each phase ends with `blood check`, `blood lint` and its tests passing (and `dotnet test` for client changes).

1. **Protocol and core:** the `peer` bit, the `PEER_*` frames in `docs/protocol.md`, `wire/`, `Wire.fs` and golden frames; consumers by connection and consumer id; `PEER_BLOCKED`; unkeyed placement by id. Done when a test drives two consumers over one connection through the core.

   Status: done.
   - Wire: `FEATURE_PEER` and the five `PEER_*` frames in `wire/` and `Wire.fs`, with golden frames `testdata/frames/peer_*.hex` checked by both.
   - Config: `[cluster]` with `[[cluster.nodes]]` and the `peer` token flag moved here from phase 3, since placement needs to know whether the broker is clustered. A `[cluster]` table needs a `peer = true` token and its own node in the list.
   - Session: `HELLO` with the bit needs a peer token (`Denied` otherwise); a peer link gets `peer_max_inflight` and `peer_heartbeat_ms`, and `PEER_*` requests on a client connection are a protocol error.
   - Core: a consumer id is the connection id for a client, or `PEER_CONSUMER | conn << 32 | consumer` for a peer consumer, so `arteria.subs` is unchanged apart from `holder`, `consumer_ids` and `starved`. Acks, nacks and extends find the lease's consumer by tag and check its connection. `PEER_BLOCKED` goes out after the deliveries of a batch, once per window change. A peer link's connection id must stay below 2^31; past it the core refuses its peer frames.
   - Store: `id_partition` and `key_partition`; a clustered broker places messages without a key by id.
   - Tests: core tests drive two peer consumers over one link (deliveries, blocked reports, tags per link, disconnect and redelivery), window changes, refusals and placement by id; session, config, `Sub` and topic tests cover the rest.
2. **Router:** `broker/cluster/router.blood` with its tests and the credit property test.

   Status: done.
   - `broker/cluster/router/*.blood` (namespace `arteria.cluster`): placement by rendezvous hashing, publishes split by destination and confirmed in the client's order, fallback to the next reachable node, re-routing when a link closes or a peer misses `forward_timeout_ms`, declares to every node with this node's answer first, topology merge on link up with conflicts counted, peer consumers on every node, client tags mapped to node tags, and the credit split of 3.3.
   - The local node is called directly: the router invokes the local broker in process (connection `SELF_CONN`, peer token) and only remote nodes get `LinkOut` frames. Broker answers for `SELF_CONN` come back through the router's `on_link` path. So tests run a whole cluster in one process (`router_tests.blood`) with the real brokers on `std.sim.SimDisk`.
   - Tests: placement spread and the 1/N move when a node joins, drained nodes, a split publish confirmed in order and deduplicated on a resend, refusals on the entry node, fallback with a cut link, a silent peer cut off by the timeout, a consumer on one node reading every node, credit below the node count, deliveries from a lost link still counted until the client finishes them, two consumers on different nodes, declares and topology merge with a conflict. A randomized test (12 seeds, 120 steps each) publishes, cuts and heals links and holds deliveries for a few steps; after every step no client holds more than its credit and `router_audit` passes, and at the end every confirmed message was delivered and no lag is left. Planted bugs (moving credit before the `OK`, an ack that does not free the window) make it fail.
   - Most of these tests run the nodes with `sync = "off"`, so nothing forks. The power loss tests run them with `sync = "group"` on the native engine with `PoolTasks` (`Tasks.Deterministic` runs out of its 64 MiB VM budget with three brokers).
   - Power loss (`router_tests.blood`, 8 seeds): messages are published through two nodes while a client on a third acks part of them, then `std.sim.Env.disk_crash()` cuts the power of every node at once, every node restarts on what its disk kept and the links come up again. Every confirmed message is then delivered or was acked before the cut, no lag is left, and acks the journals had not synced yet come again. The same test with `sync = "off"` loses confirmed messages, and it fails when group commit stops fsyncing before the confirm. The simulated disk drops every open descriptor on a crash, so the nodes of one process can only lose power together; one node going away while the others run is covered by the link tests here and the `kill -9` live test.
3. **Cluster:** peer links in the server loop, `[cluster]` config, the cluster token, topology merge, membership with `drain`. Done when the whole cluster simulation passes for 10,000 seeds.

   Status: done, with the simulation at 12 seeds of 120 steps (`router_tests.blood`), not 10,000.
   - `broker/cluster/link.blood`: one outbound peer link's state without sockets: `HELLO` with the peer bit and the cluster token, `WELCOME`, answering `PING`, its own pings on `peer_heartbeat_ms`, three silent beats or a handshake past `forward_timeout_ms` fail it, and reconnects back off from 100 ms to 5 s.
   - `broker/server.blood`: in a cluster, client requests go to the router, which calls the local broker directly and sends only remote nodes over links; broker answers for `SELF_CONN` go back to the router, and a batch settles again (up to four times) while the router has work for the local broker. Outbound links connect without blocking (`connect_start`), and a link that opens or closes tells the router. Peer sessions coming in go straight to the broker, as before.
   - `arteria serve` reads the plain cluster token from `ARTERIA_CLUSTER_TOKEN` and refuses to start in a cluster without it, or when it does not match a `peer = true` token.
   - `drain` (3.7) works through placement, which skips draining nodes.
   - Live: three local nodes pass the Blood and F# live tests against each node, and `live: a cluster delivers on one node what another node took` publishes 60 messages on one node and consumes them on another, with all nodes up, with one killed (`kill -9`), and after it restarts and its links reconnect.
4. **Clients:** address lists in the F# and Blood clients. Done when the live tests pass.

   Status: done for Blood, F#, and C#. `nodes` lists `host:port` entries; clients start at a random node, move to the next after a failed connect, a lost connection, or `CLOSE(Busy)`, and back off only after every node failed once in a row. Blood (`client/blood`), F# (`Arteria.Client`), and C# (`Arteria.Client.CSharp`) implement the same address list; the F# and Blood live tests pass against a three-node cluster.
5. **Operations:** `ctl` over many nodes, `ctl cluster status`, metrics, logs, a three-node example in `deploy/`, the benchmark.

   Status: done.
   - `GET /api/cluster` and `arteria ctl cluster`: each node's view of the others, with link state and for how long, requests in flight, forwarded messages and the mean time their confirms took, fallbacks, topology conflicts and client consumers.
   - `arteria ctl` takes several admin addresses (`--admin a:5681,b:5681` or `$ARTERIA_ADMIN`) and runs every command on each node: `status` with a node column, `logs` merged by time, `cluster` per node, JSON answers as one entry per node, and `redrive`, `purge` and `snapshot` on every node. A node that cannot be reached is reported and makes `ctl` exit 1; the others still answer.
   - Metrics `arteria_cluster_link_up{peer}`, `arteria_cluster_forwarded_total{peer}`, `arteria_cluster_forward_seconds{peer}` (a histogram per forwarded publish request, measured with the broker's millisecond clock), `arteria_cluster_fallback_total{node}`, `arteria_cluster_conflicts_total`, `arteria_cluster_consumers`. `/ready` stays per node, as 3.9 says.
   - Logs for links coming up and closing with their reason, peers that miss the forward timeout, and refused merges.
   - `deploy/cluster-local.sh` starts a three-node cluster on one machine, and the benchmark has an `arteria-cluster` broker: three nodes on one machine with publishers and consumers on different nodes (`bench/README.md`).

## 7. Risks

- **Credit split.** It is the one piece of real coordination and the most likely to hide a bug. It stays in `broker/cluster/router/`, socket-free, behind the property test.
- **Single thread.** Forwarding and peer heartbeats share the poll loop with clients. A long fsync must not delay heartbeats past three beats, so peer heartbeats are generous (1 s, 3 misses) and fsyncs already run on pool threads.
- **Order during failures.** Fallback breaks per-key order while an owner is unreachable. Users of `ordered` subscriptions must know it; the docs say it, and `arteria_cluster_fallback_total` shows when it happened.
- **Link count.** Each node holds N - 1 outbound and N - 1 inbound peer links, and a consumer has a peer consumer on every node. With many nodes, a subscription's mostly idle peer consumers on nodes that store none of its topics cost memory and `PEER_SUBSCRIBE` traffic at connect. If that shows in measurements, the entry node can skip nodes that report no data for the subscription's topics.
- **Two failure domains.** Nodes on one VM host or one rack fail together. The docs say how to place them.

## 8. Decisions

Made:

1. Keyed messages fall back to the next node when their owner is unreachable, which keeps publishes available at the cost of per-key order during the failure.
2. One multiplexed link from each node to each other node, with consumer ids in the peer frames.

Open:

1. Is losing a node's unconsumed messages with its disk acceptable for the first version, with the mirror of section 5 only on demand?
2. Is the credit split (3.3) worth its complexity, or may a client in a cluster hold up to its credit from each node? The second is a few lines, but it changes the contract the F# client relies on.
3. Native TLS is available as an optional `[tls]` switch (Blood `pkg/tls` is still pre-alpha and unaudited); plaintext peer links remain supported on private networks or WireGuard.
