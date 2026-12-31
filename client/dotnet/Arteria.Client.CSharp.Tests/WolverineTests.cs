using System.Text;
using System.Text.Json;
using Arteria.Wire;
using Arteria.Wolverine;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using NUnit.Framework;
using Wolverine;
using Wolverine.Runtime.Serialization;

namespace Arteria.Client.CSharp.Tests;

public sealed class PlainIncoming
{
    public int Id { get; set; }
    public string Run { get; set; } = "";
}

public sealed class PlainOutgoing
{
    public int Id { get; set; }
    public string Run { get; set; } = "";
}

public sealed class PlainSink
{
    public List<PlainIncoming> Received { get; } = new();
    public TaskCompletionSource<PlainIncoming> First { get; } =
        new(TaskCreationOptions.RunContinuationsAsynchronously);
}

public sealed class PlainIncomingHandler
{
    private readonly PlainSink _sink;

    public PlainIncomingHandler(PlainSink sink)
    {
        _sink = sink;
    }

    public Task Handle(PlainIncoming message, CancellationToken ct)
    {
        lock (_sink.Received)
        {
            _sink.Received.Add(message);
        }
        _sink.First.TrySetResult(message);
        return Task.CompletedTask;
    }
}

public class WolverineTests
{
    [Test]
    public async Task UseArteria_receives_plain_messages_on_named_and_default_subscriptions()
    {
        await using var broker = new MiniBroker();
        var sink = new PlainSink();
        var builder = Host.CreateDefaultBuilder();
        builder.UseWolverine(opts =>
        {
            opts.ServiceName = "plain-consumer";
            opts.Discovery.DisableConventionalDiscovery();
            opts.Discovery.IncludeType<PlainIncomingHandler>();
            opts.UseArteria(a =>
            {
                a.SubscriptionName = "plain-sub";
                a.Client.Connection.Host = "127.0.0.1";
                a.Client.Connection.Port = broker.Port;
                a.Client.Connection.Name = "plain-test";
                a.Client.Connection.Token = "test";
            });
        });
        builder.ConfigureServices(services => services.AddSingleton(sink));

        using var host = builder.Build();
        await host.StartAsync();
        try
        {
            var payload = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new PlainIncoming { Id = 5, Run = "r1" }));
            await broker.WaitAsync(
                () => broker.Received.Select(f => f.Body).OfType<DeclareSubscription>().Any(d => d.Name == "plain-sub"),
                "subscription");
            var declare = broker.Received.Select(f => f.Body).OfType<DeclareSubscription>().Single(d => d.Name == "plain-sub");
            Assert.That(declare.Topics, Does.Contain(Naming.TopicFor(typeof(PlainIncoming))));

            await broker.SendDeliveryAsync(new Delivery(
                1,
                "plain-sub",
                Naming.TopicFor(typeof(PlainIncoming)),
                0,
                0,
                1,
                1_700_000_000_000,
                Id.New(),
                "",
                new[] { new Header("type", typeof(PlainIncoming).FullName!) },
                payload));

            var received = await sink.First.Task.WaitAsync(TimeSpan.FromSeconds(10));
            Assert.That(received.Id, Is.EqualTo(5));
            Assert.That(received.Run, Is.EqualTo("r1"));
            await broker.WaitAsync(() => broker.Acked.Contains(1), "plain ack");
        }
        finally
        {
            await host.StopAsync();
        }
    }

    [Test]
    public async Task TransformDelivery_exception_nacks_on_the_origin_connection()
    {
        await using var broker = new MiniBroker();
        var builder = Host.CreateDefaultBuilder();
        builder.UseWolverine(opts =>
        {
            opts.ServiceName = "transform-consumer";
            opts.Discovery.DisableConventionalDiscovery();
            opts.Discovery.IncludeType<PlainIncomingHandler>();
            opts.UseArteria(a =>
            {
                a.SubscriptionName = "transform-sub";
                a.Client.Connection.Host = "127.0.0.1";
                a.Client.Connection.Port = broker.Port;
                a.Client.Connection.Name = "transform-test";
                a.Client.Connection.Token = "test";
                a.TransformDelivery = _ => throw new InvalidOperationException("boom");
            });
        });
        builder.ConfigureServices(services => services.AddSingleton(new PlainSink()));
        using var host = builder.Build();
        await host.StartAsync();
        try
        {
            await broker.WaitAsync(
                () => broker.Received.Select(f => f.Body).OfType<Subscribe>().Any(),
                "subscribe");
            await broker.SendDeliveryAsync(new Delivery(
                5,
                "transform-sub",
                Naming.TopicFor(typeof(PlainIncoming)),
                0,
                0,
                1,
                1_700_000_000_000,
                Id.New(),
                "",
                new[] { new Header("type", typeof(PlainIncoming).FullName!) },
                Array.Empty<byte>()));
            await broker.WaitAsync(() => broker.Nacked.Any(n => n.Tag == 5), "nack");
            var nack = broker.Nacked.Single(n => n.Tag == 5);
            Assert.That(nack.Dead, Is.False);
            Assert.That(nack.Reason, Does.Contain("boom"));
        }
        finally
        {
            await host.StopAsync();
        }
    }

    [Test]
    public async Task UseArteria_publishes_unhandled_message_types_to_their_topic()
    {
        await using var broker = new MiniBroker();
        var builder = Host.CreateDefaultBuilder();
        builder.UseWolverine(opts =>
        {
            opts.ServiceName = "plain-publisher";
            opts.Discovery.DisableConventionalDiscovery();
            opts.UseArteria(a =>
            {
                a.SubscriptionName = "publisher-sub";
                a.Client.Connection.Host = "127.0.0.1";
                a.Client.Connection.Port = broker.Port;
                a.Client.Connection.Name = "publisher-test";
                a.Client.Connection.Token = "test";
            });
        });

        using var host = builder.Build();
        await host.StartAsync();
        try
        {
            var bus = host.Services.GetRequiredService<IMessageBus>();
            await bus.PublishAsync(new PlainOutgoing { Id = 7, Run = "r2" });
            await broker.WaitAsync(() => broker.Published.Count == 1, "publish");
            var message = broker.Published[0];
            Assert.That(message.Topic, Is.EqualTo(Naming.TopicFor(typeof(PlainOutgoing))));
            var json = Encoding.UTF8.GetString(message.Body);
            Assert.That(json, Does.Contain("\"id\":7"));
            Assert.That(json, Does.Contain("\"run\":\"r2\""));
        }
        finally
        {
            await host.StopAsync();
        }
    }
}
