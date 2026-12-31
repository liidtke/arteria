using System.Net;
using System.Net.Sockets;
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

    [Test]
    public async Task Connect_preserves_trailing_bytes_after_welcome()
    {
        await using var broker = new MiniBroker
        {
            TrailingAfterWelcome = new Frame(77, new Ping()),
        };
        var options = Options(broker.Port, "trailing-test");
        await using var connection = await Connection.ConnectAsync(options.Connection);
        await broker.WaitAsync(
            () => broker.Received.Any(f => f.Body is Pong && f.Corr == 77),
            "trailing pong");
    }

    [Test]
    public async Task Write_timeout_fails_a_stalled_socket()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        _ = Task.Run(async () =>
        {
            try
            {
                using var tcp = await listener.AcceptTcpClientAsync();
                var stream = tcp.GetStream();
                var welcome = WireCodec.Encode(new Frame(1, new Welcome(WireConstants.Version, 0, 16_777_216u, 8u, 10_000u)));
                await stream.WriteAsync(welcome);
                await Task.Delay(1_500);
            }
            finally
            {
                listener.Stop();
            }
        });
        var options = new ConnectionOptions
        {
            Host = "127.0.0.1",
            Port = port,
            Name = "write-timeout-test",
            Token = "test",
            WriteTimeout = TimeSpan.FromMilliseconds(100),
        };
        await using var connection = await Connection.ConnectAsync(options);
        var message = new Message("T", "", Id.New(), Array.Empty<Header>(), new byte[8_000_000]);
        await Assert.ThrowsAsync<BrokerException>(async () => await connection.SendAsync(new Publish(new[] { message })));
    }

    [Test]
    public async Task SendRequest_racing_with_close_does_not_hang()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        _ = Task.Run(async () =>
        {
            try
            {
                using var tcp = await listener.AcceptTcpClientAsync();
                var stream = tcp.GetStream();
                var chunk = new byte[1024];
                _ = await stream.ReadAsync(chunk);
                var welcome = WireCodec.Encode(new Frame(1, new Welcome(WireConstants.Version, 0, 1_048_576u, 8u, 10_000u)));
                await stream.WriteAsync(welcome);
            }
            finally
            {
                listener.Stop();
            }
        });
        var options = new ConnectionOptions
        {
            Host = "127.0.0.1",
            Port = port,
            Name = "race-test",
            Token = "test",
        };
        await using var connection = await Connection.ConnectAsync(options);
        var requests = Enumerable.Range(1, 20).Select(async _ =>
        {
            try
            {
                await connection.RequestAsync(new Ping());
                return false;
            }
            catch
            {
                return true;
            }
        }).ToArray();
        var results = await Task.WhenAll(requests).WaitAsync(TimeSpan.FromSeconds(5));
        Assert.That(results.All(x => x), Is.True);
    }

    [Test]
    public async Task Refused_declaration_is_not_replayed_on_reconnect()
    {
        await using var broker = new MiniBroker { RefuseFirstDeclareTopic = true };
        await using var client = new ArteriaClient(new ClientOptions
        {
            Connection = new ConnectionOptions { Host = "127.0.0.1", Port = broker.Port, Name = "refused-declare", Token = "test" },
            ReconnectMin = TimeSpan.FromMilliseconds(10),
            ReconnectMax = TimeSpan.FromMilliseconds(50),
        });
        await client.StartAsync(TimeSpan.FromSeconds(5));
        BrokerException? refused = null;
        try
        {
            await client.DeclareTopicAsync("Bad");
        }
        catch (BrokerException e)
        {
            refused = e;
        }
        Assert.That(refused, Is.Not.Null);
        Assert.That(refused!.Code, Is.EqualTo(Code.Conflict));
        broker.DropConnection(0);
        await broker.WaitAsync(() => broker.ConnectionCount >= 2, "reconnect");
        await broker.WaitAsync(() => client.IsConnected, "connected");
        await Task.Delay(100);
        await client.DeclareTopicAsync("Good");
        await broker.WaitAsync(() => broker.Received.Select(f => f.Body).OfType<DeclareTopic>().Any(d => d.Name == "Good"), "good declare");
        Assert.That(broker.Received.Select(f => f.Body).OfType<DeclareTopic>().Count(d => d.Name == "Bad"), Is.EqualTo(1));
    }

    [Test]
    public async Task PublishLoop_splits_at_max_frame_and_rejects_oversized_message()
    {
        await using var broker = new MiniBroker { MaxFrame = 220, MaxInflight = 16 };
        await using var client = new ArteriaClient(new ClientOptions
        {
            Connection = new ConnectionOptions { Host = "127.0.0.1", Port = broker.Port, Name = "max-frame", Token = "test" },
            MaxBatch = 100,
        });
        await client.StartAsync(TimeSpan.FromSeconds(5));
        var body = Encoding.UTF8.GetBytes(new string('x', 50));
        var publishes = Enumerable.Range(1, 5).Select(_ => client.PublishAsync("T", body)).ToArray();
        await Task.WhenAll(publishes).WaitAsync(TimeSpan.FromSeconds(5));
        Assert.That(broker.FrameSizes.All(n => n <= 220), Is.True);
        Assert.That(broker.Received.Select(f => f.Body).OfType<Publish>().Count(), Is.GreaterThanOrEqualTo(3));
        await Assert.ThrowsAsync<BrokerException>(() => client.PublishAsync("T", new byte[300]));
        Assert.That(client.IsConnected, Is.True);
        var outcome = await client.PublishAsync("T", body).WaitAsync(TimeSpan.FromSeconds(5));
        Assert.That(outcome.Code, Is.Zero);
    }

    [Test]
    public async Task DisposeAsync_unblocks_queued_PublishAsync_callers()
    {
        await using var broker = new MiniBroker
        {
            HoldPublishes = true,
            ConfirmAfterPublishes = 1000,
            MaxInflight = 1,
        };
        var client = new ArteriaClient(Options(broker.Port, "dispose-test"));
        await client.StartAsync(TimeSpan.FromSeconds(5));
        var checkFailure = true;
        var tasks = Enumerable.Range(1, 10).Select(async _ =>
        {
            try
            {
                await client.PublishAsync("T", Encoding.UTF8.GetBytes("queued"));
                return false;
            }
            catch
            {
                return true;
            }
        }).ToArray();
        await Task.Delay(100);
        await client.DisposeAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(5));
        var results = await Task.WhenAll(tasks).WaitAsync(TimeSpan.FromSeconds(5));
        Assert.That(checkFailure && results.All(x => x), Is.True);
    }

    [Test]
    public async Task Stale_delivery_settlement_stays_on_originating_connection()
    {
        await using var broker = new MiniBroker();
        var oldSeen = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var oldGate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var newSeen = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var newGate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await using var client = new ArteriaClient(new ClientOptions
        {
            Connection = new ConnectionOptions { Host = "127.0.0.1", Port = broker.Port, Name = "stale-tag", Token = "test" },
            ReconnectMin = TimeSpan.FromMilliseconds(10),
            ReconnectMax = TimeSpan.FromMilliseconds(50),
        });
        await client.StartAsync(TimeSpan.FromSeconds(5));
        await client.SubscribeAsync("sub", 4, async d =>
        {
            if (Encoding.UTF8.GetString(d.Body) == "old")
            {
                oldSeen.TrySetResult();
                await oldGate.Task;
            }
            else
            {
                newSeen.TrySetResult();
                await newGate.Task;
            }
        });
        await broker.WaitAsync(() => broker.Received.Select(f => f.Body).OfType<Subscribe>().Any(), "subscribe");
        var oldDelivery = new Delivery(1, "sub", "T", 0, 0, 1, 1, Id.New(), "",
            Array.Empty<Header>(), Encoding.UTF8.GetBytes("old"));
        await broker.SendDeliveryAsync(oldDelivery, 0);
        await oldSeen.Task.WaitAsync(TimeSpan.FromSeconds(5));
        broker.DropConnection(0);
        await broker.WaitAsync(() => broker.ConnectionCount >= 2, "reconnect");
        await broker.WaitAsync(() => broker.Received.Select(f => f.Body).OfType<Subscribe>().Count() >= 2, "resubscribe");
        var freshDelivery = new Delivery(1, "sub", "T", 0, 0, 1, 1, Id.New(), "",
            Array.Empty<Header>(), Encoding.UTF8.GetBytes("new"));
        await broker.SendDeliveryAsync(freshDelivery, 1);
        await newSeen.Task.WaitAsync(TimeSpan.FromSeconds(5));
        oldGate.TrySetResult();
        await Task.Delay(300);
        Assert.That(broker.Acked.ToArray(), Does.Not.Contain(1UL));
        newGate.TrySetResult();
        await broker.WaitAsync(() => broker.Acked.Contains(1UL), "new ack");
    }
}
