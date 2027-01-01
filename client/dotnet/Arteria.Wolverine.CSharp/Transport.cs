using System.Collections.Concurrent;
using Arteria.Wire;
using Wolverine;
using Wolverine.Configuration;
using Wolverine.Runtime;
using Wolverine.Runtime.Routing;
using Wolverine.Transports;
using Wolverine.Transports.Sending;

namespace Arteria.Wolverine;

public static class Naming
{
    public static string TopicFor(string messageTypeName)
    {
        if (messageTypeName is null)
        {
            throw new ArgumentNullException(nameof(messageTypeName));
        }
        var chars = messageTypeName.Select(c =>
            char.IsAsciiLetterOrDigit(c) || c is '.' or '_' or '-' ? c : '_').ToArray();
        var s = new string(chars);
        if (s.StartsWith('.'))
        {
            s = "_" + s[1..];
        }
        return s.Length > 200 ? s[..200] : s;
    }

    public static string TopicFor(Type messageType) =>
        TopicFor(messageType.FullName ?? messageType.Name);
}

public sealed class OutgoingHeaders
{
    public List<Header> Items { get; } = new();
}

public sealed class ArteriaMapper : EnvelopeMapper<Delivery, OutgoingHeaders>
{
    public ArteriaMapper(Endpoint endpoint) : base(endpoint) { }

    protected override void writeOutgoingHeader(OutgoingHeaders outgoing, string key, string? value)
    {
        if (value is not null)
        {
            outgoing.Items.Add(new Header(key, value));
        }
    }

    protected override bool tryReadIncomingHeader(Delivery incoming, string key, out string? value)
    {
        foreach (var header in incoming.Headers)
        {
            if (header.Key == key)
            {
                value = header.Value;
                return true;
            }
        }
        value = null;
        return false;
    }

    protected override void writeIncomingHeaders(Delivery incoming, Envelope envelope)
    {
        foreach (var header in incoming.Headers)
        {
            envelope.Headers[header.Key] = header.Value;
        }
    }
}

public sealed class ArteriaEnvelope : Envelope
{
    public ArteriaEnvelope(ulong tag, Connection connection)
    {
        Tag = tag;
        Connection = connection;
    }

    public ArteriaEnvelope(ulong tag) : this(tag, null!)
    {
    }

    public ulong Tag { get; }
    public Connection Connection { get; }
}

public abstract class ArteriaEndpoint : Endpoint
{
    protected ArteriaEndpoint(Uri uri, EndpointRole role) : base(uri, role) { }

    protected override bool supportsMode(EndpointMode mode) =>
        mode is EndpointMode.Inline or EndpointMode.BufferedInMemory;
}

public sealed class ArteriaTopic : ArteriaEndpoint, ISender
{
    private readonly ArteriaTransport _transport;
    private bool _declared;
    private ArteriaMapper? _mapper;

    public ArteriaTopic(ArteriaTransport transport, string name)
        : base(new Uri($"arteria://topic/{name}"), EndpointRole.Application)
    {
        _transport = transport;
        TopicName = name;
        BrokerRole = "topic";
        EndpointName = name;
        Mode = EndpointMode.Inline;
    }

    public string TopicName { get; }

    private ArteriaMapper Mapper => _mapper ??= new ArteriaMapper(this);

    public override ValueTask<IListener> BuildListenerAsync(IWolverineRuntime runtime, IReceiver receiver) =>
        throw new NotSupportedException("Arteria topics are not listened to directly; use the subscription");

    protected override ISender CreateSender(IWolverineRuntime runtime) => this;

    public bool SupportsNativeScheduledSend => false;
    public Uri Destination => Uri;

    public Task<bool> PingAsync() => Task.FromResult(_transport.Client.IsConnected);

    public async ValueTask SendAsync(Envelope envelope)
    {
        var client = _transport.Client;
        if (!_declared)
        {
            await client.DeclareTopicAsync(TopicName, _transport.Settings.Partitions).ConfigureAwait(false);
            _declared = true;
        }

        var headers = new OutgoingHeaders();
        Mapper.MapEnvelopeToOutgoing(envelope, headers);
        var data = await envelope.GetDataAsync().ConfigureAwait(false) ?? Array.Empty<byte>();
        await client.PublishAsync(
            TopicName,
            data,
            envelope.PartitionKey ?? "",
            headers.Items,
            Id.OfGuid(envelope.Id)).ConfigureAwait(false);
    }
}

public sealed class ArteriaSubscription : ArteriaEndpoint
{
    private readonly ArteriaTransport _transport;

    public ArteriaSubscription(ArteriaTransport transport, string name)
        : base(new Uri($"arteria://subscription/{name}"), EndpointRole.Application)
    {
        _transport = transport;
        SubscriptionName = name;
        BrokerRole = "subscription";
        EndpointName = name;
        Mode = EndpointMode.Inline;
    }

    public SortedSet<string> Topics { get; } = new(StringComparer.Ordinal);
    public string SubscriptionName { get; }
    internal ResolvedSubscription ResolvedSettings => _transport.Settings.ResolveSubscription(SubscriptionName);

    public override async ValueTask<IListener> BuildListenerAsync(IWolverineRuntime runtime, IReceiver receiver)
    {
        var listener = new ArteriaListener(this, _transport, runtime, receiver);
        _transport.TrackListener(listener);
        await listener.StartAsync().ConfigureAwait(false);
        return listener;
    }

    protected override ISender CreateSender(IWolverineRuntime runtime) =>
        throw new NotSupportedException("send to an Arteria topic, not to a subscription");
}

public sealed class ArteriaTransport : TransportBase<ArteriaEndpoint>, IAsyncDisposable
{
    private readonly ConcurrentDictionary<string, ArteriaTopic> _topics = new();
    private readonly ConcurrentDictionary<string, ArteriaSubscription> _subscriptions = new();
    private readonly ConcurrentDictionary<ArteriaListener, byte> _listeners = new();
    private readonly object _clientLock = new();
    private ArteriaClient? _client;
    private int _disposed;

    public ArteriaTransport() : base("arteria", "Arteria", Array.Empty<string>()) { }

    public ArteriaOptions Settings { get; set; } = new();

    internal ArteriaClient Client
    {
        get
        {
            lock (_clientLock)
            {
                return _client ??= Settings.ClientFactory?.Invoke() ?? new ArteriaClient(Settings.Client);
            }
        }
    }

    public override async ValueTask InitializeAsync(IWolverineRuntime runtime)
    {
        if (string.IsNullOrEmpty(Settings.SubscriptionName))
        {
            Settings.SubscriptionName = Naming.TopicFor(runtime.Options.ServiceName);
        }
        await Client.StartAsync(Settings.ConnectTimeout).ConfigureAwait(false);
    }

    protected override IEnumerable<ArteriaEndpoint> endpoints() =>
        _topics.Values.Cast<ArteriaEndpoint>().Concat(_subscriptions.Values);

    protected override ArteriaEndpoint findEndpointByUri(Uri uri)
    {
        var name = uri.Segments.Length > 0 ? uri.Segments[^1].Trim('/') : "";
        return uri.Host == "subscription"
            ? Subscription(name)
            : Topic(name);
    }

    internal void TrackListener(ArteriaListener listener) => _listeners.TryAdd(listener, 0);

    internal void UntrackListener(ArteriaListener listener) => _listeners.TryRemove(listener, out _);

    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return;
        }
        // Drain every listener before disposing the shared client/store they settle through.
        foreach (var listener in _listeners.Keys)
        {
            try
            {
                await listener.StopAsync().ConfigureAwait(false);
            }
            catch
            {
            }
        }
        var client = _client;
        if (client is not null)
        {
            await client.DisposeAsync().ConfigureAwait(false);
        }
        if (Settings is IAsyncDisposable disposable)
        {
            await disposable.DisposeAsync().ConfigureAwait(false);
        }
    }

    public ArteriaTopic Topic(string name) =>
        _topics.GetOrAdd(name, n => new ArteriaTopic(this, n));

    public ArteriaSubscription Subscription(string name) =>
        _subscriptions.GetOrAdd(name, n => new ArteriaSubscription(this, n));
}

public sealed class ArteriaListener : IListener, ISupportDeadLetterQueue
{
    private readonly ArteriaSubscription _endpoint;
    private readonly ArteriaTransport _transport;
    private readonly IReceiver _receiver;
    private readonly ArteriaMapper _mapper;
    private readonly object _lifecycleLock = new();
    private int _inFlight;
    private bool _accepting = true;
    private TaskCompletionSource? _drained;
    private Task? _stopTask;
    private bool _settlementsBlocked;

    public ArteriaListener(ArteriaSubscription endpoint, ArteriaTransport transport, IWolverineRuntime runtime, IReceiver receiver)
    {
        _endpoint = endpoint;
        _transport = transport;
        _receiver = receiver;
        _mapper = new ArteriaMapper(endpoint);
    }

    public Uri Address => _endpoint.Uri;
    public IHandlerPipeline Pipeline => _receiver.Pipeline;

    public async Task StartAsync()
    {
        var client = _transport.Client;
        var topics = _endpoint.Topics.ToList();
        var settings = _endpoint.ResolvedSettings;

        // Declare topics concurrently so 300-table startup does not pay 300 serial RTTs.
        var concurrency = Math.Max(1, _transport.Settings.DeclarationConcurrency);
        if (topics.Count <= 1 || concurrency == 1)
        {
            foreach (var topic in topics)
            {
                await client.DeclareTopicAsync(topic, _transport.Settings.Partitions).ConfigureAwait(false);
            }
        }
        else
        {
            using var gate = new SemaphoreSlim(Math.Min(concurrency, topics.Count), Math.Min(concurrency, topics.Count));
            var declarations = topics.Select(async topic =>
            {
                await gate.WaitAsync().ConfigureAwait(false);
                try
                {
                    await client.DeclareTopicAsync(topic, _transport.Settings.Partitions).ConfigureAwait(false);
                }
                finally
                {
                    gate.Release();
                }
            });
            await Task.WhenAll(declarations).ConfigureAwait(false);
        }

        await client.DeclareSubscriptionAsync(
            _endpoint.SubscriptionName,
            topics,
            settings.Mode,
            settings.Retry).ConfigureAwait(false);
        await client.ConsumeWithConnectionAsync(
            _endpoint.SubscriptionName,
            settings.Credit,
            (connection, delivery) => DispatchTracked(connection, delivery)).ConfigureAwait(false);
    }

    private void DispatchTracked(Connection connection, Delivery delivery)
    {
        Task task;
        lock (_lifecycleLock)
        {
            if (!_accepting)
            {
                return;
            }
            _inFlight++;
            task = Task.Run(() => ProcessDeliveryAsync(connection, delivery));
        }
        _ = CompleteTrackedAsync(task);
    }

    private async Task CompleteTrackedAsync(Task task)
    {
        try
        {
            await task.ConfigureAwait(false);
        }
        catch
        {
        }
        TaskCompletionSource? drained = null;
        lock (_lifecycleLock)
        {
            _inFlight--;
            if (_inFlight == 0 && _drained is not null)
            {
                drained = _drained;
                _drained = null;
            }
        }
        drained?.TrySetResult();
    }

    private async Task BestEffortSettleAsync(Func<Task> settle)
    {
        Task started;
        lock (_lifecycleLock)
        {
            if (_settlementsBlocked)
            {
                return;
            }
            try
            {
                started = settle();
            }
            catch
            {
                return;
            }
        }
        try
        {
            await started.ConfigureAwait(false);
        }
        catch
        {
        }
    }

    private async Task ProcessDeliveryAsync(Connection connection, Delivery delivery)
    {
        var client = _transport.Client;
        var options = _transport.Settings;
        var tag = delivery.Tag;
        try
        {
            if (options.TransformDelivery is not null)
            {
                delivery = await options.TransformDelivery(delivery).ConfigureAwait(false);
                tag = delivery.Tag;
            }

            var envelope = ToEnvelope(connection, delivery);
            if (options.TryGetTopicType(delivery.Topic, out var messageType))
            {
                envelope.SetMessageType(messageType);
            }
            await _receiver.ReceivedAsync(this, envelope).ConfigureAwait(false);
        }
        catch (DeliveryAckException)
        {
            await BestEffortSettleAsync(() => client.AckOnAsync(connection, tag)).ConfigureAwait(false);
        }
        catch (DeliveryRetryException e)
        {
            await BestEffortSettleAsync(() => client.NackOnAsync(connection, tag, false, e.Message)).ConfigureAwait(false);
        }
        catch (DeliveryDeadLetterException e)
        {
            await BestEffortSettleAsync(() => client.NackOnAsync(connection, tag, true, e.Message)).ConfigureAwait(false);
        }
        catch (Exception e)
        {
            options.Client.Log?.Invoke($"receive failed: {e.Message}");
            await BestEffortSettleAsync(() =>
                client.NackOnAsync(connection, tag, false, $"{e.GetType().Name}: {e.Message}")).ConfigureAwait(false);
        }
    }

    private ArteriaEnvelope ToEnvelope(Connection connection, Delivery delivery)
    {
        var envelope = new ArteriaEnvelope(delivery.Tag, connection);
        _mapper.MapIncomingToEnvelope(envelope, delivery);
        envelope.Data = delivery.Body;
        envelope.Destination = _endpoint.Uri;
        if (string.IsNullOrEmpty(envelope.MessageType))
        {
            foreach (var header in delivery.Headers)
            {
                if (header.Key == "type")
                {
                    envelope.MessageType = header.Value;
                    break;
                }
            }
        }
        return envelope;
    }

    public ValueTask CompleteAsync(Envelope envelope)
    {
        return envelope is ArteriaEnvelope { Connection: not null } e
            ? new ValueTask(BestEffortSettleAsync(() => _transport.Client.AckOnAsync(e.Connection, e.Tag)))
            : ValueTask.CompletedTask;
    }

    public ValueTask DeferAsync(Envelope envelope)
    {
        return envelope is ArteriaEnvelope { Connection: not null } e
            ? new ValueTask(BestEffortSettleAsync(() =>
                _transport.Client.NackOnAsync(e.Connection, e.Tag, false, "deferred")))
            : ValueTask.CompletedTask;
    }

    public Task StopAsync() => StopAsync(CancellationToken.None);

    public Task StopAsync(CancellationToken cancellationToken)
    {
        lock (_lifecycleLock)
        {
            return _stopTask ??= StopCoreAsync(cancellationToken);
        }
    }

    private async Task StopCoreAsync(CancellationToken cancellationToken)
    {
        var settings = _transport.Settings;
        var timeout = settings.ShutdownTimeout;
        try
        {
            try
            {
                var stop = _transport.Client.StopConsumingAsync(_endpoint.SubscriptionName);
                if (timeout == Timeout.InfiniteTimeSpan)
                {
                    await stop.WaitAsync(cancellationToken).ConfigureAwait(false);
                }
                else
                {
                    await stop.WaitAsync(timeout, cancellationToken).ConfigureAwait(false);
                }
            }
            catch (TimeoutException)
            {
                settings.Client.Log?.Invoke($"timed out stopping subscription '{_endpoint.SubscriptionName}'");
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception e)
            {
                settings.Client.Log?.Invoke(
                    $"error stopping subscription '{_endpoint.SubscriptionName}': {e.Message}");
            }
            finally
            {
                lock (_lifecycleLock)
                {
                    _accepting = false;
                }
            }

            while (true)
            {
                Task? wait = null;
                lock (_lifecycleLock)
                {
                    if (_inFlight == 0)
                    {
                        break;
                    }
                    _drained ??= new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                    wait = _drained.Task;
                }
                try
                {
                    if (timeout == Timeout.InfiniteTimeSpan)
                    {
                        await wait.WaitAsync(cancellationToken).ConfigureAwait(false);
                    }
                    else
                    {
                        await wait.WaitAsync(timeout, cancellationToken).ConfigureAwait(false);
                    }
                }
                catch (TimeoutException)
                {
                    settings.Client.Log?.Invoke(
                        $"timed out draining {_inFlight} in-flight deliveries for '{_endpoint.SubscriptionName}'");
                    break;
                }
                catch (OperationCanceledException)
                {
                    break;
                }
            }
        }
        finally
        {
            lock (_lifecycleLock)
            {
                _accepting = false;
                _settlementsBlocked = true;
            }
        }
    }

    ValueTask IListener.StopAsync() => new(StopAsync());

    public ValueTask DisposeAsync()
    {
        _transport.UntrackListener(this);
        return new ValueTask(StopAsync());
    }

    public bool NativeDeadLetterQueueEnabled => true;

    public Task MoveToErrorsAsync(Envelope envelope, Exception ex)
    {
        if (envelope is not ArteriaEnvelope { Connection: not null } e)
        {
            return Task.CompletedTask;
        }
        if (ex is DeliveryAckException)
        {
            return BestEffortSettleAsync(() => _transport.Client.AckOnAsync(e.Connection, e.Tag));
        }
        var dead = ex is DeadLetterException
            || ex is DeliveryDeadLetterException
            || (ex is not DeliveryRetryException && !_transport.Settings.RetryInBroker);
        return BestEffortSettleAsync(() =>
            _transport.Client.NackOnAsync(e.Connection, e.Tag, dead, $"{ex.GetType().Name}: {ex.Message}"));
    }
}

public sealed class ArteriaRoutingConvention : IMessageRoutingConvention
{
    private readonly ArteriaTransport _transport;
    private readonly HashSet<Type> _handled = new();
    private readonly Dictionary<Type, string> _typeSubscriptions = new();
    private readonly Dictionary<string, string> _topicSubscriptions = new(StringComparer.Ordinal);

    public ArteriaRoutingConvention(ArteriaTransport transport)
    {
        _transport = transport;
        foreach (var (name, settings) in transport.Settings.NamedSubscriptions)
        {
            foreach (var type in settings.MessageTypes)
            {
                if (_typeSubscriptions.TryGetValue(type, out var other) && other != name)
                {
                    throw new InvalidOperationException(
                        $"message type {type.FullName} is assigned to subscriptions '{other}' and '{name}'; a message type may belong to only one subscription");
                }
                _typeSubscriptions[type] = name;
            }
            foreach (var topic in settings.Topics)
            {
                if (_topicSubscriptions.TryGetValue(topic, out var other) && other != name)
                {
                    throw new InvalidOperationException(
                        $"topic '{topic}' is assigned to subscriptions '{other}' and '{name}'; a topic may belong to only one subscription");
                }
                _topicSubscriptions[topic] = name;
            }
        }
    }

    private string DefaultSubscription(IWolverineRuntime runtime)
    {
        var name = string.IsNullOrEmpty(_transport.Settings.SubscriptionName)
            ? Naming.TopicFor(runtime.Options.ServiceName)
            : _transport.Settings.SubscriptionName;
        _transport.Settings.SubscriptionName = name;
        return name;
    }

    public void DiscoverListeners(IWolverineRuntime runtime, IReadOnlyList<Type> handledMessageTypes)
    {
        foreach (var type in handledMessageTypes)
        {
            _handled.Add(type);
        }
        var external = handledMessageTypes
            .Where(t => t.Namespace is not null && !t.Namespace.StartsWith("Wolverine", StringComparison.Ordinal))
            .ToList();
        var defaultName = DefaultSubscription(runtime);

        foreach (var (type, name) in _typeSubscriptions)
        {
            if (!_handled.Contains(type))
            {
                throw new InvalidOperationException(
                    $"subscription '{name}' names message type {type.FullName}, but this host has no handler for it");
            }
        }
        foreach (var (name, settings) in _transport.Settings.NamedSubscriptions)
        {
            if (name != defaultName && settings.MessageTypes.Count == 0 && settings.Topics.Count == 0)
            {
                throw new InvalidOperationException(
                    $"subscription '{name}' has no MessageTypes or Topics; add at least one or remove it");
            }
        }
        foreach (var type in external)
        {
            var mapped = _transport.Settings.GetTypeTopics(type);
            if (mapped.Count == 0)
            {
                mapped = new[] { Naming.TopicFor(type) };
            }
            foreach (var topic in mapped)
            {
                var name = _topicSubscriptions.TryGetValue(topic, out var assignedTopic)
                    ? assignedTopic
                    : _typeSubscriptions.TryGetValue(type, out var assignedType)
                        ? assignedType
                        : defaultName;
                var sub = _transport.Subscription(name);
                sub.Topics.Add(topic);
                sub.IsListener = true;
            }
        }
    }

    public IEnumerable<Endpoint> DiscoverSenders(Type messageType, IWolverineRuntime runtime)
    {
        if (_handled.Contains(messageType))
        {
            return Enumerable.Empty<Endpoint>();
        }
        var mapped = _transport.Settings.GetTypeTopics(messageType);
        if (mapped.Count == 0)
        {
            mapped = new[] { Naming.TopicFor(messageType) };
        }
        var endpoints = new List<Endpoint>(mapped.Count);
        foreach (var name in mapped)
        {
            var topic = _transport.Topic(name);
            lock (topic)
            {
                if (!topic.Subscriptions.Any(s => s.Matches(messageType)))
                {
                    var sub = Subscription.ForType(messageType);
                    var prop = typeof(Subscription).GetProperty(
                        "IsFromConvention",
                        System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
                    prop?.SetValue(sub, true);
                    topic.Subscriptions.Add(sub);
                }
            }
            endpoints.Add(runtime.Endpoints.GetOrBuildSendingAgent(topic.Uri).Endpoint);
        }
        return endpoints;
    }
}

public static class ArteriaExtensions
{
    public static ArteriaTransport UseArteria(this WolverineOptions options, Action<ArteriaOptions> configure)
    {
        ArgumentNullException.ThrowIfNull(configure);
        var transport = options.Transports.GetOrCreate<ArteriaTransport>();
        configure(transport.Settings);
        options.RouteWith(new ArteriaRoutingConvention(transport));
        return transport;
    }
}
