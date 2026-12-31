using System.Text;
using Arteria;
using Arteria.Wire;
using NUnit.Framework;

namespace Arteria.Client.CSharp.Tests;

public class ClientTests
{
    private static ClientOptions Options(int port, string name = "csharp-test", int maxBatch = 1) => new()
    {
        Connection = new ConnectionOptions
        {
            Host = "127.0.0.1",
            Port = port,
            Name = name,
            Token = "test",
        },
        MaxBatch = maxBatch,
    };

    [Test]
    public async Task Client_declares_publishes_batches_consumes_and_settles()
    {
        await using var broker = new MiniBroker();
        await using var client = new ArteriaClient(Options(broker.Port));
        await client.StartAsync(TimeSpan.FromSeconds(5));
        Assert.That(client.IsConnected, Is.True);

        await client.DeclareTopicAsync("T", 2, 100, 300, 400);
        await client.DeclareSubscriptionAsync("sub", new[] { "T" }, Mode.Shared, new Retry(5, Backoff.Fixed, 50, 500, 1000));

        var outcome = await client.PublishAsync("T", Encoding.UTF8.GetBytes("one"), "k", new[] { new Header("type", "T") });
        Assert.That(outcome, Is.EqualTo(new Outcome(0, 0, 0)));

        var messages = Enumerable.Range(1, 5)
            .Select(i => new Message("batch", "k", Id.New(), new[] { new Header("n", i.ToString()) }, Encoding.UTF8.GetBytes($"m{i}")))
            .ToList();
        var outcomes = await client.PublishBatchAsync(messages);
        Assert.That(outcomes.Select(o => o.Offset), Is.EqualTo(new ulong[] { 1, 2, 3, 4, 5 }));

        var handled = new TaskCompletionSource<Delivery>(TaskCreationOptions.RunContinuationsAsynchronously);
        await client.SubscribeAsync("sub", 4, d =>
        {
            handled.TrySetResult(d);
            return Task.CompletedTask;
        });
        var delivery = new Delivery(9, "sub", "T", 0, 0, 1, 1_700_000_000_000, Id.New(), "k",
            new[] { new Header("type", "T") }, Encoding.UTF8.GetBytes("payload"));
        await broker.SendDeliveryAsync(delivery);
        var got = await handled.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.That(got.Tag, Is.EqualTo(9));
        await broker.WaitAsync(() => broker.Acked.Contains(9), "ack");

        await client.AckAsync(10);
        await client.NackAsync(11, false, "retry");
        await client.NackAsync(12, true, "dead");
        await client.ExtendAsync(13, TimeSpan.FromSeconds(60));
        await broker.WaitAsync(() => broker.Nacked.Count == 2, "nacks");
        Assert.That(broker.Nacked[0], Is.EqualTo((11ul, false, "retry")));
        Assert.That(broker.Nacked[1], Is.EqualTo((12ul, true, "dead")));

        await client.StopConsumingAsync("sub");
        var types = broker.Received.Select(f => f.Body).ToList();
        Assert.That(types.OfType<DeclareTopic>().Single().MinAgeMs, Is.EqualTo(400));
        Assert.That(types.OfType<DeclareSubscription>().Single().Retry.MaxAttempts, Is.EqualTo(5));
        Assert.That(broker.Published.Select(m => Encoding.UTF8.GetString(m.Body)),
            Is.EqualTo(new[] { "one", "m1", "m2", "m3", "m4", "m5" }));
    }

    [Test]
    public async Task Concurrent_publishes_pipeline_before_confirms()
    {
        await using var broker = new MiniBroker { HoldPublishes = true, ConfirmAfterPublishes = 4 };
        await using var client = new ArteriaClient(Options(broker.Port, maxBatch: 1));
        await client.StartAsync(TimeSpan.FromSeconds(5));

        var tasks = Enumerable.Range(1, 4)
            .Select(i => client.PublishAsync("t", Encoding.UTF8.GetBytes($"m{i}")))
            .ToArray();
        var outcomes = await Task.WhenAll(tasks).WaitAsync(TimeSpan.FromSeconds(5));

        Assert.That(outcomes.Select(o => o.Offset), Is.EqualTo(new ulong[] { 0, 1, 2, 3 }));
        Assert.That(broker.Published.Select(m => Encoding.UTF8.GetString(m.Body)),
            Is.EqualTo(new[] { "m1", "m2", "m3", "m4" }));
    }

    [Test]
    public async Task Concurrent_acks_are_batched_into_multi_tag_frames()
    {
        await using var broker = new MiniBroker();
        await using var client = new ArteriaClient(Options(broker.Port));
        await client.StartAsync(TimeSpan.FromSeconds(5));

        var tasks = Enumerable.Range(1, 20).Select(i => client.AckAsync((ulong)i)).ToArray();
        await Task.WhenAll(tasks).WaitAsync(TimeSpan.FromSeconds(5));
        await broker.WaitAsync(() => broker.Acked.Count == 20, "acks");

        var frames = broker.Received.Select(f => f.Body).OfType<Ack>().ToList();
        Assert.That(frames.Count, Is.LessThan(20));
        Assert.That(frames.Any(f => f.Tags.Count > 1), Is.True);
        Assert.That(
            frames.SelectMany(f => f.Tags).OrderBy(t => t),
            Is.EqualTo(Enumerable.Range(1, 20).Select(i => (ulong)i)));
    }

    [Test]
    public async Task Subscribe_dead_letter_and_failure_use_dead_and_retry_nacks()
    {
        await using var broker = new MiniBroker();
        await using var client = new ArteriaClient(Options(broker.Port));
        await client.StartAsync(TimeSpan.FromSeconds(5));
        await client.SubscribeAsync("sub", 4, d => d.Tag == 1
            ? Task.FromException(new DeadLetterException("bad"))
            : Task.FromException(new InvalidOperationException("boom")));
        await broker.WaitAsync(() => broker.Received.Select(f => f.Body).OfType<Subscribe>().Any(), "subscribe");

        await broker.SendDeliveryAsync(new Delivery(1, "sub", "T", 0, 0, 1, 1, Id.New(), "", Array.Empty<Header>(), Array.Empty<byte>()));
        await broker.SendDeliveryAsync(new Delivery(2, "sub", "T", 0, 1, 1, 1, Id.New(), "", Array.Empty<Header>(), Array.Empty<byte>()));
        await broker.WaitAsync(() => broker.Nacked.Count == 2, "nacks");
        Assert.That(broker.Nacked.Any(n => n.Tag == 1 && n.Dead), Is.True);
        Assert.That(broker.Nacked.Any(n => n.Tag == 2 && !n.Dead && n.Reason == "boom"), Is.True);
    }

    [Test]
    public async Task Client_rotates_past_close_busy_and_reconnects()
    {
        await using var broker = new MiniBroker(rejectFirst: true);
        await using var client = new ArteriaClient(new ClientOptions
        {
            Connection = new ConnectionOptions { Host = "127.0.0.1", Port = broker.Port, Name = "rotate", Token = "test" },
            Nodes = new List<string> { $"127.0.0.1:{broker.Port}", $"127.0.0.1:{broker.Port}" },
            ReconnectMin = TimeSpan.FromMilliseconds(20),
            ReconnectMax = TimeSpan.FromMilliseconds(50),
        });

        await client.StartAsync(TimeSpan.FromSeconds(5));
        var outcome = await client.PublishAsync("t", Encoding.UTF8.GetBytes("after-busy"));

        Assert.That(broker.RejectedCount, Is.EqualTo(1));
        Assert.That(outcome.Code, Is.Zero);
        Assert.That(client.IsConnected, Is.True);
    }
}
