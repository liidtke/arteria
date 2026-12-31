# Arteria architecture

High-level component view of a single broker node and the clients and tools around it.
For the wire protocol see [`protocol.md`](protocol.md), for clustering [`cluster.md`](cluster.md)
and for the admin surface [`admin.md`](admin.md). An interactive rendering of the same diagram
is in [`architecture.html`](architecture.html).

```mermaid
flowchart LR
    subgraph Clients["Clients"]
        blood["Blood client<br/>arteria.client"]
        fs["F# client<br/>Arteria.Client + Wolverine"]
        cs["C# client<br/>Arteria.Client.CSharp + Wolverine"]
    end

    subgraph Tools["Admin tooling"]
        ctl["arteria ctl"]
        tui["arteria tui"]
        ops["curl / Prometheus /<br/>health probes"]
    end

    subgraph Wire["Shared codec"]
        codec["arteria.wire<br/>frame codec, golden frames"]
    end

    subgraph Broker["arteria broker (single process, poll loop)"]
        server["server + session<br/>TCP accept, bytes, framing,<br/>outbox and backpressure"]
        admin["admin HTTP<br/>/health /ready /metrics /api/*"]
        cluster["arteria.cluster<br/>router: placement, peer links,<br/>credit split, forward"]
        core["broker core<br/>open, declare, publish,<br/>consume, settle, inspect"]
        subs["arteria.subs<br/>subscriptions: credit, leases,<br/>retries, DLQ, ordered mode"]
        store["arteria.store<br/>topics, partitions, segment logs,<br/>seal, dedup, checkpoints, $dlq"]
        flusher["flusher + fsio<br/>group/interval fsync, snapshots"]
        config["config<br/>arteria.toml + env overrides"]
        log["logging<br/>structured events,<br/>log history, OTLP export"]
    end

    subgraph Disk["Local filesystem"]
        data["data_dir<br/>segment logs, journals,<br/>checkpoints"]
        backup["backup_dir<br/>snapshots"]
    end

    subgraph Peers["Cluster peers (optional)"]
        peer["arteria nodes<br/>same wire protocol,<br/>PEER_* frames"]
    end

    subgraph External["External services"]
        otlp["OTLP collector"]
    end

    blood -->|"TCP :5680"| server
    fs -->|"TCP :5680"| server
    cs -->|"TCP :5680"| server
    blood -.-> codec
    fs -.-> codec
    cs -.-> codec
    server <--> codec

    ctl -->|"HTTP admin API"| admin
    tui -->|"HTTP admin API"| admin
    ops -->|"HTTP admin API"| admin

    server <--> core
    server <--> cluster
    cluster <-->|"peer links<br/>TCP :5680"| peer
    core <--> subs
    core <--> store
    subs <--> store
    store <--> flusher
    flusher <--> data
    admin --> config
    admin --> core
    admin --> subs
    admin --> cluster
    admin --> log
    admin --> flusher
    server --> config
    server --> log
    cluster --> log
    core --> log
    log -.->|"OTLP when configured"| otlp
    admin -->|"snapshot copy"| backup
```

## Topic topology: retry and dead letters

A topic fans out to every bound subscription. Each subscription owns its delivery state: credit-based
consumers, in-place delayed retries, and a dead-letter topic when a message cannot be delivered.
Admin redrive copies pending dead letters back into the subscription through its
`$redrive.<subscription>` stream.

```mermaid
flowchart LR
    P["Producer<br/>keyed / id publish"] --> T["Topic T<br/>P partitions, segment logs, dedup"]
    T -->|fanout| S["Subscription S<br/>shared / ordered, retry policy"]
    T -->|fanout| O["Other subscriptions<br/>own cursors and policies"]

    subgraph Life["Delivery lifecycle inside one subscription"]
        D["DELIVER<br/>tag, lease, attempt"] --> C["Consumer<br/>within credit window"]
        C -->|ACK| A["ACK -> settle<br/>offset checkpointed, credit freed"]
        C -->|"NACK retry / lease expiry"| R["Retry schedule<br/>in-place delayed retry,<br/>backoff + jitter, attempt below max_attempts"]
        R -->|"attempt + 1 after backoff"| D
        C -->|"NACK dead"| Q["$dlq.<subscription><br/>dead-letter topic log (1 partition)"]
        R -->|max_attempts| Q
        Q -->|"admin purge"| X["drop pending DLQ,<br/>advance floor"]
        Q -->|"admin redrive (copy)"| RD["$redrive.<subscription><br/>ordinary topic stream"]
        RD -->|"consumed as normal stream"| D
    end
    S --> D
```

- **Fanout** happens at publish time: every subscription bound to the topic reads the same records
  from its own cursor.
- **Retry** is in place: the subscription holds the message with a due time and backoff (with
  jitter) until `max_attempts`; a `NACK(retry)` or an expired lease reschedules it without a
  separate retry topic.
- **Dead letters** go to `$dlq.<subscription>` on `NACK(dead)` or when attempts are exhausted.
  `$dlq.*` and `$redrive.*` are ordinary stored topics; the subscription's streams include its
  `$redrive` topic, so redriven messages are delivered like any other stream, while the DLQ keeps
  unredriven records down to its floor.

## Reading the diagram

- **Clients and tools** speak to the node only through boundaries: the client wire protocol
  (`broker/session.blood` drives it socket-free, `broker/server.blood` moves the bytes) and the
  admin HTTP API (`broker/admin.blood`). All three client libraries share the `arteria.wire`
  codec and its golden frames.
- **Broker core** (`broker/core/`) is socket-free logic: open, declare, publish, consume,
  settle and inspect. It coordinates subscriptions (`broker/subs/`, the delivery state machine
  with its journal) and storage (`broker/store/`, append-only segment logs per topic/partition
  with sealing, retention and checkpoints).
- **Durability** lives below the core: `broker/flusher.blood` and `broker/fsio.blood` apply
  the configured sync policy and write snapshots; `data_dir` holds logs, journals and
  checkpoints, `backup_dir` holds snapshots.
- **Cluster** (`broker/cluster/`) is an optional layer that routes publishes to a partition's
  owner, mirrors subscriptions across nodes via peer links speaking the same wire protocol,
  and splits credit, without changing the core's semantics.
- **Cross-cutting**: `config.blood` loads TOML plus environment overrides, `log.blood` records
  structured events and optionally exports them over OTLP, `admin.blood` serves the operations
  API and metrics, and `ctl`/`tui` are thin admin clients.
