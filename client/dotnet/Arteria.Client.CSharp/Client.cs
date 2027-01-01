using System.Collections.Concurrent;
using System.Text;
using System.Threading.Channels;
using Arteria.Wire;

namespace Arteria;

/// <summary>
/// A reconnecting Arteria client: remembers declarations and consumers, replays them on every
/// connection, batches concurrent publishes and delivers with credit. It rotates across broker
/// nodes on disconnects and <c>CLOSE(Busy)</c>/<c>CLOSE(ShuttingDown)</c>.
/// </summary>
public sealed class ArteriaClient : IAsyncDisposable
{
    private sealed record Consumer(string Subscription, uint Credit, System.Action<Connection, Delivery> OnDelivery);
    private sealed record PendingPublish(Connection Connection, Message Message, TaskCompletionSource<Outcome> Reply);
    private sealed record AckItem(Connection Connection, ulong Tag, TaskCompletionSource Sent);

    private readonly ClientOptions _options;
    private readonly Action<string> _log;
    private readonly List<Body> _declares = new();
    private readonly HashSet<Body> _declared = new();
    private readonly Dictionary<Body, Task> _declaring = new();
    private readonly object _declareLock = new();
    private readonly ConcurrentDictionary<string, Consumer> _consumers = new();
    private static readonly TimeSpan AckLinger = TimeSpan.FromMilliseconds(1);
    private const int MaxAckBatch = 1024;
    private readonly Channel<PendingPublish> _queue =
        Channel.CreateUnbounded<PendingPublish>(new UnboundedChannelOptions { SingleReader = true });
    private readonly Channel<AckItem> _ackQueue =
        Channel.CreateUnbounded<AckItem>(new UnboundedChannelOptions { SingleReader = true });
    private readonly TaskCompletionSource _firstConnect = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly CancellationTokenSource _stop = new();
    private readonly object _startLock = new();
    private Connection? _current;
    private Task[] _loops = Array.Empty<Task>();
    private int _disposed;

    public ArteriaClient(ClientOptions options)
    {
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _log = options.Log ?? (_ => { });
    }

    public bool IsConnected => _current is { IsOpen: true };

    private Connection Connected()
    {
        var c = _current;
        if (c is { IsOpen: true })
        {
            return c;
        }
        throw new BrokerException(Code.Protocol, "not connected to the broker");
    }

    private void Route(Connection connection, Delivery delivery)
    {
        if (_consumers.TryGetValue(delivery.Subscription, out var consumer))
        {
            consumer.OnDelivery(connection, delivery);
        }
    }

    private async Task AttachAsync(Connection connection, Consumer consumer)
    {
        _ = await connection.RequestAsync(new Subscribe(consumer.Subscription, consumer.Credit)).ConfigureAwait(false);
    }

    private static bool IsDeclarationRefusal(Code code) =>
        code is Code.Conflict or Code.Denied or Code.UnknownTopic or Code.Invalid;

    private static void ObserveFault(Task task)
    {
        if (task.IsCompleted)
        {
            _ = task.Exception;
            return;
        }
        _ = task.ContinueWith(
            static t => _ = t.Exception,
            CancellationToken.None,
            TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously,
            TaskScheduler.Default);
    }

    private async Task SetUpAsync(Connection connection)
    {
        connection.OnDelivery = delivery => Route(connection, delivery);
        connection.OnError = (code, text) => _log($"broker error {code}: {text}");
        List<Body> replay;
        lock (_declareLock)
        {
            _declared.Clear();
            replay = new List<Body>(_declares);
        }
        var replies = new List<Task<Body>>(replay.Count);
        var next = 0;
        var ready = false;
        try
        {
            // Send every declaration frame in order without waiting for its reply, then await
            // the replies in order. On 300+ topics this turns 300 RTTs into one round trip.
            foreach (var declaration in replay)
            {
                replies.Add(await connection.SendRequestAsync(declaration).ConfigureAwait(false));
            }
            for (; next < replies.Count; next++)
            {
                try
                {
                    _ = await replies[next].ConfigureAwait(false);
                }
                catch (BrokerException e) when (IsDeclarationRefusal(e.Code))
                {
                    lock (_declareLock)
                    {
                        _declares.Remove(replay[next]);
                        _declared.Remove(replay[next]);
                    }
                    throw;
                }
                lock (_declareLock)
                {
                    if (_declares.Contains(replay[next]))
                    {
                        _declared.Add(replay[next]);
                    }
                }
            }
            foreach (var consumer in _consumers.Values)
            {
                await AttachAsync(connection, consumer).ConfigureAwait(false);
            }
            _current = connection;
            ready = true;
        }
        finally
        {
            for (var i = next; i < replies.Count; i++)
            {
                ObserveFault(replies[i]);
            }
            if (!ready)
            {
                lock (_declareLock)
                {
                    _declared.Clear();
                }
            }
        }
    }

    private async Task ConnectLoopAsync()
    {
        var nodes = Nodes.OfOptions(_options).ToArray();
        var delay = _options.ReconnectMin;
        var at = Random.Shared.Next(nodes.Length);
        var failed = 0;
        var healthyAfter = TimeSpan.FromSeconds(5);
        async Task BackoffAsync()
        {
            var factor = 0.75 + 0.5 * Random.Shared.NextDouble();
            var wait = TimeSpan.FromTicks((long)(delay.Ticks * factor));
            try
            {
                await Task.Delay(wait, _stop.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
            }
            delay = TimeSpan.FromTicks(Math.Min(_options.ReconnectMax.Ticks, delay.Ticks * 2));
        }
        while (!_stop.IsCancellationRequested)
        {
            var (host, port) = nodes[at % nodes.Length];
            try
            {
                var connection = await Connection.ConnectAsync(CloneConnection(host, port), _stop.Token).ConfigureAwait(false);
                try
                {
                    await SetUpAsync(connection).ConfigureAwait(false);
                }
                catch
                {
                    await connection.CloseAsync().ConfigureAwait(false);
                    throw;
                }
                _firstConnect.TrySetResult();
                _log($"connected to {host}:{port}");
                var connectedAt = DateTime.UtcNow;
                var why = await connection.Closed.ConfigureAwait(false);
                _current = null;
                at++;
                var loadShed = why is BrokerException broker
                    && broker.Code is Code.Busy or Code.ShuttingDown;
                if (loadShed)
                {
                    // Load-shedding is not a healthy close: keep the failure/delay state so a
                    // single busy node cannot be hammered in a tight reconnect loop.
                    failed++;
                }
                else if (DateTime.UtcNow - connectedAt >= healthyAfter)
                {
                    delay = _options.ReconnectMin;
                    failed = 0;
                }
                else
                {
                    failed++;
                }
                if (!_stop.IsCancellationRequested)
                {
                    _log($"connection to {host}:{port} lost: {why.Message}");
                }
                if (failed >= nodes.Length && !_stop.IsCancellationRequested)
                {
                    failed = 0;
                    await BackoffAsync().ConfigureAwait(false);
                }
            }
            catch (OperationCanceledException) when (_stop.IsCancellationRequested)
            {
                break;
            }
            catch (Exception e)
            {
                _log($"cannot connect to {host}:{port}: {e.Message}");
                at++;
                failed++;
                if (failed >= nodes.Length)
                {
                    failed = 0;
                    await BackoffAsync().ConfigureAwait(false);
                }
            }
        }
    }

    private ConnectionOptions CloneConnection(string host, int port)
    {
        var clone = _options.Connection.Clone();
        clone.Host = host;
        clone.Port = port;
        return clone;
    }

    private static void FailAll(IEnumerable<PendingPublish> batch, Exception error)
    {
        foreach (var pending in batch)
        {
            pending.Reply.TrySetException(error);
        }
    }

    private static Exception ConnectionClosed(Connection connection) =>
        connection.Closed.IsCompletedSuccessfully
            ? connection.Closed.Result
            : new BrokerException(Code.Protocol, "connection closed");

    private static async Task AwaitConfirmAsync(IReadOnlyList<PendingPublish> batch, Task<Body> reply)
    {
        try
        {
            var body = await reply.ConfigureAwait(false);
            if (body is Confirm confirm && confirm.Outcomes.Count == batch.Count)
            {
                for (var i = 0; i < batch.Count; i++)
                {
                    var outcome = confirm.Outcomes[i];
                    if (outcome.Code == 0)
                    {
                        batch[i].Reply.TrySetResult(outcome);
                    }
                    else
                    {
                        batch[i].Reply.TrySetException(
                            new BrokerException((Code)outcome.Code, $"publish to {batch[i].Message.Topic} refused"));
                    }
                }
            }
            else
            {
                FailAll(batch, new BrokerException(Code.Protocol, $"expected CONFIRM, got {body.GetType().Name}"));
            }
        }
        catch (Exception e)
        {
            FailAll(batch, e);
        }
    }

    private const long PublishOverhead = 11;

    private static long MessageBytes(Message m)
    {
        var n = 2L + Encoding.UTF8.GetByteCount(m.Topic)
            + 2L + Encoding.UTF8.GetByteCount(m.Key)
            + 16L + 2L + 4L + m.Body.Length;
        foreach (var h in m.Headers)
        {
            n += 4L + Encoding.UTF8.GetByteCount(h.Key) + Encoding.UTF8.GetByteCount(h.Value);
        }
        return n;
    }

    private async Task PublishLoopAsync()
    {
        PendingPublish? carry = null;
        try
        {
            while (!_stop.IsCancellationRequested)
            {
                PendingPublish first;
                if (carry is not null)
                {
                    first = carry;
                    carry = null;
                }
                else
                {
                    first = await _queue.Reader.ReadAsync(_stop.Token).ConfigureAwait(false);
                }
                var sent = new List<PendingPublish> { first };
                try
                {
                    // Bind the wire write to the same connection whose publish-window permit this
                    // item acquired. A queued publish from a failed connection must not leak onto
                    // the next connection generation.
                    var c = first.Connection;
                    if (!c.IsOpen)
                    {
                        FailAll(sent, ConnectionClosed(c));
                        continue;
                    }
                    var maxFrame = (long)c.Session.MaxFrame;
                    var firstBytes = PublishOverhead + MessageBytes(first.Message);
                    if (firstBytes > maxFrame)
                    {
                        first.Reply.TrySetException(new BrokerException(
                            Code.TooLarge,
                            $"message needs {firstBytes} bytes, over max_frame {maxFrame}"));
                        continue;
                    }
                    var batch = new List<PendingPublish> { first };
                    var totalBytes = firstBytes;
                    while (batch.Count < _options.MaxBatch && _queue.Reader.TryRead(out var more))
                    {
                        if (!ReferenceEquals(more.Connection, c))
                        {
                            carry = more;
                            break;
                        }
                        var extra = MessageBytes(more.Message);
                        if (totalBytes + extra > maxFrame)
                        {
                            carry = more;
                            break;
                        }
                        batch.Add(more);
                        totalBytes += extra;
                    }
                    sent = batch;
                    var reply = await c.SendRequestAsync(new Publish(batch.Select(p => p.Message).ToList())).ConfigureAwait(false);
                    // Do not await the confirm here: keep writing frames up to max_inflight, like the F# client.
                    _ = AwaitConfirmAsync(batch, reply);
                }
                catch (Exception e)
                {
                    FailAll(sent, e);
                }
            }
        }
        catch (OperationCanceledException)
        {
        }
        if (carry is not null)
        {
            carry.Reply.TrySetCanceled();
        }
    }

    private async Task AckLoopAsync()
    {
        try
        {
            while (!_stop.IsCancellationRequested)
            {
                var first = await _ackQueue.Reader.ReadAsync(_stop.Token).ConfigureAwait(false);
                // Let handlers that finish together share one frame.
                await Task.Delay(AckLinger, _stop.Token).ConfigureAwait(false);
                var items = new List<AckItem>(MaxAckBatch) { first };
                while (items.Count < MaxAckBatch && _ackQueue.Reader.TryRead(out var item))
                {
                    items.Add(item);
                }
                var groups = new Dictionary<Connection, List<AckItem>>();
                foreach (var item in items)
                {
                    if (!groups.TryGetValue(item.Connection, out var group))
                    {
                        group = new List<AckItem>();
                        groups[item.Connection] = group;
                    }
                    group.Add(item);
                }
                foreach (var pair in groups)
                {
                    var connection = pair.Key;
                    var group = pair.Value;
                    if (!connection.IsOpen)
                    {
                        var error = new BrokerException(Code.Protocol, "connection closed");
                        foreach (var item in group)
                        {
                            item.Sent.TrySetException(error);
                        }
                        continue;
                    }
                    try
                    {
                        await connection.SendAsync(new Ack(group.Select(a => a.Tag).ToList())).ConfigureAwait(false);
                        foreach (var item in group)
                        {
                            item.Sent.TrySetResult();
                        }
                    }
                    catch (Exception e)
                    {
                        foreach (var item in group)
                        {
                            item.Sent.TrySetException(e);
                        }
                    }
                }
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception e)
        {
            _log($"cannot send acks: {e.Message}");
        }
        while (_ackQueue.Reader.TryRead(out var left))
        {
            left.Sent.TrySetCanceled();
        }
    }

    public async Task StartAsync(TimeSpan? timeout = null, CancellationToken ct = default)
    {
        lock (_startLock)
        {
            if (_loops.Length == 0)
            {
                _loops = new[]
                {
                    Task.Run(ConnectLoopAsync),
                    Task.Run(PublishLoopAsync),
                    Task.Run(AckLoopAsync),
                };
            }
        }
        var wait = timeout ?? TimeSpan.FromSeconds(10);
        try
        {
            await _firstConnect.Task.WaitAsync(wait, ct).ConfigureAwait(false);
        }
        catch (TimeoutException)
        {
            throw new BrokerException(
                Code.Protocol,
                $"broker at {_options.Connection.Host}:{_options.Connection.Port} not reachable in {wait}");
        }
    }

    private async Task DeclareAsync(Body body)
    {
        TaskCompletionSource? owned = null;
        Task wait;
        Connection? connection = null;
        lock (_declareLock)
        {
            if (_current is { IsOpen: true } && _declared.Contains(body))
            {
                return;
            }
            if (!_declares.Contains(body))
            {
                _declares.Add(body);
            }
            if (_declaring.TryGetValue(body, out var existing))
            {
                wait = existing;
            }
            else
            {
                connection = Connected();
                owned = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                _declaring[body] = owned.Task;
                wait = owned.Task;
            }
        }
        if (owned is null)
        {
            await wait.ConfigureAwait(false);
            return;
        }
        try
        {
            _ = await connection!.RequestAsync(body).ConfigureAwait(false);
            lock (_declareLock)
            {
                if (_declares.Contains(body))
                {
                    _declared.Add(body);
                }
            }
            owned.TrySetResult();
        }
        catch (BrokerException e) when (IsDeclarationRefusal(e.Code))
        {
            lock (_declareLock)
            {
                _declares.Remove(body);
                _declared.Remove(body);
            }
            owned.TrySetException(e);
            throw;
        }
        catch (Exception e)
        {
            owned.TrySetException(e);
            throw;
        }
        finally
        {
            lock (_declareLock)
            {
                _declaring.Remove(body);
            }
        }
    }

    public Task DeclareTopicAsync(string name) =>
        DeclareAsync(new DeclareTopic(name, 0, 0, 0, 0));

    public Task DeclareTopicAsync(string name, ushort partitions) =>
        DeclareAsync(new DeclareTopic(name, partitions, 0, 0, 0));

    public Task DeclareTopicAsync(string name, ushort partitions, ulong maxBytes, ulong maxAgeMs, ulong minAgeMs) =>
        DeclareAsync(new DeclareTopic(name, partitions, maxBytes, maxAgeMs, minAgeMs));

    public Task DeclareSubscriptionAsync(
        string name,
        IEnumerable<string> topics,
        Mode mode = Mode.Shared,
        Retry? retry = null)
    {
        var sorted = topics.OrderBy(t => t, StringComparer.Ordinal).ToList();
        return DeclareAsync(new DeclareSubscription(name, sorted, mode, retry ?? Retry.Default));
    }

    public async Task<Outcome> PublishAsync(Message message)
    {
        var connection = Connected();
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(_stop.Token, connection.StopToken);
        try
        {
            await connection.AcquirePublishPermitAsync(linked.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            throw new BrokerException(Code.Protocol, "connection closed");
        }
        catch (ObjectDisposedException)
        {
            throw new BrokerException(Code.Protocol, "connection closed");
        }
        try
        {
            var reply = new TaskCompletionSource<Outcome>(TaskCreationOptions.RunContinuationsAsynchronously);
            if (!_queue.Writer.TryWrite(new PendingPublish(connection, message, reply)))
            {
                throw new BrokerException(Code.ShuttingDown, "client is stopping");
            }
            return await reply.Task.ConfigureAwait(false);
        }
        finally
        {
            connection.ReleasePublishPermit();
        }
    }

    public Task<Outcome> PublishAsync(
        string topic,
        byte[] body,
        string key = "",
        IReadOnlyList<Header>? headers = null,
        Id? id = null) =>
        PublishAsync(new Message(topic, key, id ?? Id.New(), headers ?? Array.Empty<Header>(), body));

    public async Task<IReadOnlyList<Outcome>> PublishBatchAsync(IEnumerable<Message> messages)
    {
        var all = messages.ToList();
        if (all.Count == 0)
        {
            return Array.Empty<Outcome>();
        }
        var maxBatch = Math.Max(1, _options.MaxBatch);
        var results = new List<Outcome>();
        var offset = 0;
        while (offset < all.Count)
        {
            var c = Connected();
            var maxFrame = (long)c.Session.MaxFrame;
            var chunkLimit = Math.Max(1, Math.Min(maxBatch, checked((int)c.Session.MaxInflight)));
            var chunk = new List<Message>(chunkLimit);
            var bytes = PublishOverhead;
            while (chunk.Count < chunkLimit && offset + chunk.Count < all.Count)
            {
                var next = all[offset + chunk.Count];
                var size = MessageBytes(next);
                if (bytes + size > maxFrame)
                {
                    if (chunk.Count == 0)
                    {
                        throw new BrokerException(
                            Code.TooLarge,
                            $"message needs {bytes + size} bytes, over max_frame {maxFrame}");
                    }
                    break;
                }
                chunk.Add(next);
                bytes += size;
            }
            var permits = 0;
            try
            {
                using (var linked = CancellationTokenSource.CreateLinkedTokenSource(_stop.Token, c.StopToken))
                {
                    try
                    {
                        for (var i = 0; i < chunk.Count; i++)
                        {
                            await c.AcquirePublishPermitAsync(linked.Token).ConfigureAwait(false);
                            permits++;
                        }
                    }
                    catch (OperationCanceledException)
                    {
                        throw new BrokerException(Code.Protocol, "connection closed");
                    }
                    catch (ObjectDisposedException)
                    {
                        throw new BrokerException(Code.Protocol, "connection closed");
                    }
                }
                var reply = await c.RequestAsync(new Publish(chunk)).ConfigureAwait(false);
                if (reply is Confirm confirm && confirm.Outcomes.Count == chunk.Count)
                {
                    results.AddRange(confirm.Outcomes);
                }
                else
                {
                    throw new BrokerException(Code.Protocol, $"expected CONFIRM, got {reply.GetType().Name}");
                }
            }
            finally
            {
                for (var i = 0; i < permits; i++)
                {
                    c.ReleasePublishPermit();
                }
            }
            offset += chunk.Count;
        }
        return results;
    }

    public Task ConsumeAsync(string subscription, uint credit, System.Action<Delivery> onDelivery)
    {
        ArgumentNullException.ThrowIfNull(onDelivery);
        return ConsumeWithConnectionAsync(subscription, credit, (_, delivery) => onDelivery(delivery));
    }

    public async Task ConsumeWithConnectionAsync(string subscription, uint credit, System.Action<Connection, Delivery> onDelivery)
    {
        ArgumentNullException.ThrowIfNull(onDelivery);
        var consumer = new Consumer(subscription, credit, onDelivery);
        _consumers[subscription] = consumer;
        if (_current is { IsOpen: true } live)
        {
            await AttachAsync(live, consumer).ConfigureAwait(false);
        }
    }

    public Task Consume(string subscription, uint credit, System.Action<Delivery> onDelivery) =>
        ConsumeAsync(subscription, credit, onDelivery);

    public async Task StopConsumingAsync(string subscription)
    {
        _consumers.TryRemove(subscription, out _);
        if (_current is { IsOpen: true } live)
        {
            _ = await live.RequestAsync(new Unsubscribe(subscription)).ConfigureAwait(false);
        }
    }

    public Task AckAsync(ulong tag) => AckOnAsync(Connected(), tag);

    public async Task AckOnAsync(Connection? connection, ulong tag)
    {
        if (connection is null || !connection.IsOpen)
        {
            return;
        }
        var sent = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        if (!_ackQueue.Writer.TryWrite(new AckItem(connection, tag, sent)))
        {
            throw new BrokerException(Code.ShuttingDown, "client is stopping");
        }
        try
        {
            await sent.Task.ConfigureAwait(false);
        }
        catch when (!connection.IsOpen)
        {
        }
    }

    public Task NackAsync(ulong tag, bool deadLetter, string reason, TimeSpan? delay = null) =>
        NackOnAsync(Connected(), tag, deadLetter, reason, delay);

    public async Task NackOnAsync(Connection? connection, ulong tag, bool deadLetter, string reason, TimeSpan? delay = null)
    {
        if (connection is null || !connection.IsOpen)
        {
            return;
        }
        var delayMs = delay is null ? 0u : (uint)Math.Max(0, delay.Value.TotalMilliseconds);
        var text = reason.Length > 1000 ? reason[..1000] : reason;
        try
        {
            await connection.SendAsync(new Nack(tag, deadLetter ? Arteria.Wire.Action.Dead : Arteria.Wire.Action.Retry, delayMs, text))
                .ConfigureAwait(false);
        }
        catch when (!connection.IsOpen)
        {
        }
    }

    public Task ExtendAsync(ulong tag, TimeSpan lease) => ExtendOnAsync(Connected(), tag, lease);

    public async Task ExtendOnAsync(Connection? connection, ulong tag, TimeSpan lease)
    {
        if (connection is null || !connection.IsOpen)
        {
            return;
        }
        var leaseMs = (uint)Math.Max(0, lease.TotalMilliseconds);
        try
        {
            await connection.SendAsync(new Extend(tag, leaseMs)).ConfigureAwait(false);
        }
        catch when (!connection.IsOpen)
        {
        }
    }

    public Task SubscribeAsync(string subscription, uint credit, Func<Delivery, Task> handler)
    {
        ArgumentNullException.ThrowIfNull(handler);
        var run = async (Connection connection, Delivery delivery) =>
        {
            try
            {
                try
                {
                    await handler(delivery).ConfigureAwait(false);
                    await AckOnAsync(connection, delivery.Tag).ConfigureAwait(false);
                }
                catch (DeadLetterException dead)
                {
                    await NackOnAsync(connection, delivery.Tag, true, dead.Reason).ConfigureAwait(false);
                }
                catch (Exception e)
                {
                    await NackOnAsync(connection, delivery.Tag, false, e.Message).ConfigureAwait(false);
                }
            }
            catch (Exception e)
            {
                _log($"cannot settle delivery {delivery.Tag}: {e.Message}");
            }
        };
        return ConsumeWithConnectionAsync(subscription, credit, (connection, delivery) => _ = Task.Run(() => run(connection, delivery)));
    }

    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return;
        }
        _stop.Cancel();
        _firstConnect.TrySetCanceled();
        _queue.Writer.TryComplete();
        _ackQueue.Writer.TryComplete();
        if (_current is { } current)
        {
            try { await current.CloseAsync().ConfigureAwait(false); } catch { }
        }
        Task[] loops;
        lock (_startLock)
        {
            loops = _loops;
        }
        try
        {
            await Task.WhenAll(loops).ConfigureAwait(false);
        }
        catch
        {
        }
        while (_ackQueue.Reader.TryRead(out var left))
        {
            left.Sent.TrySetCanceled();
        }
        while (_queue.Reader.TryRead(out var pending))
        {
            pending.Reply.TrySetCanceled();
        }
    }
}
