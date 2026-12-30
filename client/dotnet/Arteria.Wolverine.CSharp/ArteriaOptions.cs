using System.Collections.Concurrent;
using Arteria.Wire;

namespace Arteria.Wolverine;

public sealed class ArteriaSubscriptionOptions
{
    public uint? Credit { get; set; }
    public Mode? Mode { get; set; }
    public Retry? Retry { get; set; }
    public List<Type> MessageTypes { get; } = new();

    internal ResolvedSubscription Resolve(uint defaultCredit, Mode defaultMode, Retry defaultRetry) =>
        new(Credit ?? defaultCredit, Mode ?? defaultMode, Retry ?? defaultRetry);
}

internal sealed record ResolvedSubscription(uint Credit, Mode Mode, Retry Retry);

/// <summary>How the transport connects and consumes. Mirrors the F# ArteriaOptions.</summary>
public class ArteriaOptions
{
    public ClientOptions Client { get; set; } = ClientOptions.Default;
    public string SubscriptionName { get; set; } = "";
    public uint Credit { get; set; } = 64;
    public Mode Mode { get; set; } = Mode.Shared;
    public Retry Retry { get; set; } = Retry.Default;
    public ushort Partitions { get; set; }
    public bool RetryInBroker { get; set; } = true;
    public TimeSpan ConnectTimeout { get; set; } = TimeSpan.FromSeconds(10);
    public Func<Delivery, Task<Delivery>>? TransformDelivery { get; set; }

    private readonly ConcurrentDictionary<string, ArteriaSubscriptionOptions> _subscriptions = new();
    private readonly Dictionary<string, Type> _topicTypes = new(StringComparer.Ordinal);
    private readonly Dictionary<Type, string> _typeTopics = new();
    private readonly object _mapLock = new();

    internal Func<ArteriaClient>? ClientFactory { get; set; }

    internal ConcurrentDictionary<string, ArteriaSubscriptionOptions> NamedSubscriptions => _subscriptions;

    public ArteriaSubscriptionOptions AddSubscription(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("a subscription name is required", nameof(name));
        }
        return _subscriptions.GetOrAdd(name, _ => new ArteriaSubscriptionOptions());
    }

    public ArteriaSubscriptionOptions AddSubscription(string name, Action<ArteriaSubscriptionOptions> configure)
    {
        ArgumentNullException.ThrowIfNull(configure);
        var settings = AddSubscription(name);
        configure(settings);
        return settings;
    }

    internal ResolvedSubscription ResolveSubscription(string name) =>
        _subscriptions.TryGetValue(name, out var settings)
            ? settings.Resolve(Credit, Mode, Retry)
            : new ResolvedSubscription(Credit, Mode, Retry);

    /// <summary>Override the topic name for a message type.</summary>
    public void MapTypeToTopic(Type messageType, string topic)
    {
        lock (_mapLock)
        {
            _typeTopics[messageType] = topic;
        }
    }

    /// <summary>Declare the CLR type dispatched for deliveries arriving on <paramref name="topic"/>.</summary>
    public void MapTopicToType(string topic, Type messageType)
    {
        lock (_mapLock)
        {
            _topicTypes[topic] = messageType;
        }
    }

    public void MapTypeToTopic<T>(string topic) => MapTypeToTopic(typeof(T), topic);
    public void MapTopicToType<T>(string topic) => MapTopicToType(topic, typeof(T));

    internal bool TryGetTypeTopic(Type messageType, out string topic)
    {
        lock (_mapLock)
        {
            return _typeTopics.TryGetValue(messageType, out topic!);
        }
    }

    internal bool TryGetTopicType(string topic, out Type messageType)
    {
        lock (_mapLock)
        {
            return _topicTypes.TryGetValue(topic, out messageType!);
        }
    }
}

/// <summary>A delivery transform can skip dispatch by throwing these control exceptions.</summary>
public sealed class DeliveryAckException : Exception
{
    public DeliveryAckException() : base("ack without dispatch") { }
}

public sealed class DeliveryRetryException : Exception
{
    public DeliveryRetryException(string reason) : base(reason) { }
}

public sealed class DeliveryDeadLetterException : Exception
{
    public DeliveryDeadLetterException(string reason) : base(reason) { }
}
