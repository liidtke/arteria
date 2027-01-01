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
        var ex = await Assert.ThrowsAsync<BrokerException>(async () =>
            await connection.SendAsync(new Publish(new[] { message })));
        Assert.That(ex!.Message, Is.EqualTo("write timed out"));
        Assert.That(connection.IsOpen, Is.False);
        var closed = await connection.Closed.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.That(closed, Is.SameAs(ex));
        await connection.DisposeAsync();
        await connection.DisposeAsync();
        var afterClose = await Assert.ThrowsAsync<BrokerException>(async () =>
            await connection.SendAsync(new Ping()));
        Assert.That(afterClose, Is.SameAs(ex));
    }

    [Test]
    public async Task Close_and_DisposeAsync_are_idempotent_and_reject_later_operations()
    {
        await using var broker = new MiniBroker();
        var options = Options(broker.Port, "close-disposal");
        var connection = await Connection.ConnectAsync(options.Connection);
        await connection.CloseAsync();
        Assert.That(connection.IsOpen, Is.False);
        var closed = await connection.Closed.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.That(closed, Is.InstanceOf<BrokerException>());

        await connection.DisposeAsync();
        await connection.DisposeAsync();
        await connection.CloseAsync();
        var sendError = await Assert.ThrowsAsync<BrokerException>(async () =>
            await connection.SendAsync(new Ping()));
        Assert.That(sendError, Is.SameAs(closed));
        var requestError = await Assert.ThrowsAsync<BrokerException>(async () =>
            await connection.RequestAsync(new Ping()));
        Assert.That(requestError, Is.SameAs(closed));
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
    public async Task PublishBatch_splits_at_max_frame_and_rejects_oversized_message()
    {
        await using var broker = new MiniBroker { MaxFrame = 220, MaxInflight = 16 };
        await using var client = new ArteriaClient(new ClientOptions
        {
            Connection = new ConnectionOptions { Host = "127.0.0.1", Port = broker.Port, Name = "batch-max-frame", Token = "test" },
            MaxBatch = 100,
        });
        await client.StartAsync(TimeSpan.FromSeconds(5));
        var messages = Enumerable.Range(1, 5)
            .Select(i => new Message(
                "batch",
                "",
                Id.New(),
                Array.Empty<Header>(),
                Encoding.UTF8.GetBytes($"m{i}".PadRight(50, 'x'))))
            .ToList();
        var outcomes = await client.PublishBatchAsync(messages).WaitAsync(TimeSpan.FromSeconds(5));

        Assert.That(broker.FrameSizes.All(n => n <= 220), Is.True);
        Assert.That(broker.Received.Select(f => f.Body).OfType<Publish>().Count(), Is.GreaterThanOrEqualTo(3));
        Assert.That(broker.Published.Select(m => Encoding.UTF8.GetString(m.Body)),
            Is.EqualTo(messages.Select(m => Encoding.UTF8.GetString(m.Body))));
        Assert.That(outcomes.Select(o => o.Offset), Is.EqualTo(new ulong[] { 0, 1, 2, 3, 4 }));

        var before = broker.Received.Count;
        var oversized = await Assert.ThrowsAsync<BrokerException>(() => client.PublishBatchAsync(new[]
        {
            new Message("batch", "", Id.New(), Array.Empty<Header>(), new byte[300]),
        }));
        Assert.That(oversized!.Code, Is.EqualTo(Code.TooLarge));
        await Task.Delay(50);
        Assert.That(broker.Received.Count, Is.EqualTo(before));
        Assert.That(client.IsConnected, Is.True);
        var outcome = await client.PublishAsync("batch", Encoding.UTF8.GetBytes("after")).WaitAsync(TimeSpan.FromSeconds(5));
        Assert.That(outcome.Code, Is.Zero);
    }

    [Test]
    public async Task Repeated_equal_DeclareSubscription_is_replayed_once_after_reconnect()
    {
        await using var broker = new MiniBroker();
        await using var client = new ArteriaClient(new ClientOptions
        {
            Connection = new ConnectionOptions { Host = "127.0.0.1", Port = broker.Port, Name = "declare-dedup", Token = "test" },
            ReconnectMin = TimeSpan.FromMilliseconds(10),
            ReconnectMax = TimeSpan.FromMilliseconds(50),
        });
        await client.StartAsync(TimeSpan.FromSeconds(5));
        await client.DeclareSubscriptionAsync("sub", new[] { "a", "b" });
        await client.DeclareSubscriptionAsync("sub", new[] { "a", "b" });
        await client.DeclareSubscriptionAsync("sub", new[] { "b", "a" });
        var before = broker.Received.Select(f => f.Body).OfType<DeclareSubscription>().Count();
        Assert.That(before, Is.EqualTo(1));

        broker.DropConnection(0);
        await broker.WaitAsync(() => broker.ConnectionCount >= 2, "reconnect");
        await broker.WaitAsync(() => client.IsConnected, "connected");
        await broker.WaitAsync(
            () => broker.Received.Select(f => f.Body).OfType<DeclareSubscription>().Count() > before,
            "declare replay");
        await Task.Delay(150);
        var replayed = broker.Received.Select(f => f.Body).OfType<DeclareSubscription>().Count() - before;
        Assert.That(replayed, Is.EqualTo(1));
        Assert.That(broker.Received.Select(f => f.Body).OfType<DeclareSubscription>()
            .All(d => d.Topics.SequenceEqual(new[] { "a", "b" })), Is.True);
    }

    [Test]
    public async Task Reconnect_replay_pipelines_300_declarations_in_order_before_replies()
    {
        await using var broker = new MiniBroker();
        await using var client = new ArteriaClient(new ClientOptions
        {
            Connection = new ConnectionOptions { Host = "127.0.0.1", Port = broker.Port, Name = "pipeline-replay", Token = "test" },
            ReconnectMin = TimeSpan.FromMilliseconds(10),
            ReconnectMax = TimeSpan.FromMilliseconds(50),
        });
        await client.StartAsync(TimeSpan.FromSeconds(5));
        var names = Enumerable.Range(0, 300).Select(i => $"topic-{i:D3}").ToList();
        foreach (var name in names)
        {
            await client.DeclareTopicAsync(name, 2, 10, 20, 30);
        }
        await client.DeclareSubscriptionAsync("sub", new[] { names[0] });
        await client.ConsumeAsync("sub", 1, _ => { });
        Assert.That(broker.Received.Select(f => f.Body).OfType<DeclareTopic>().Count(), Is.EqualTo(300));
        Assert.That(broker.Received.Select(f => f.Body).OfType<DeclareSubscription>().Count(), Is.EqualTo(1));
        Assert.That(broker.Received.Select(f => f.Body).OfType<Subscribe>().Count(), Is.EqualTo(1));

        broker.HoldDeclareRepliesUntil = 300;
        broker.DropConnection(0);
        await broker.WaitAsync(
            () => broker.ConnectionCount >= 2
                && client.IsConnected
                && broker.Received.Select(f => f.Body).OfType<DeclareTopic>().Count() == 600,
            "pipelined replay",
            10_000);
        await Task.Delay(100);

        var bodies = broker.Received.Select(f => f.Body).ToList();
        var topics = bodies.OfType<DeclareTopic>().ToList();
        Assert.That(topics.Count, Is.EqualTo(600));
        Assert.That(topics.Take(300).Select(t => t.Name), Is.EqualTo(names));
        Assert.That(topics.Skip(300).Select(t => t.Name), Is.EqualTo(names));
        Assert.That(topics.All(t => t.Partitions == 2 && t.MaxBytes == 10 && t.MaxAgeMs == 20 && t.MinAgeMs == 30), Is.True);
        Assert.That(bodies.OfType<DeclareSubscription>().Count(), Is.EqualTo(2));
        var subscribes = bodies.OfType<Subscribe>().ToList();
        Assert.That(subscribes.Count, Is.EqualTo(2));
        Assert.That(subscribes.All(s => s.Subscription == "sub"), Is.True);
        var lastDeclare = bodies.FindLastIndex(b => b is DeclareTopic or DeclareSubscription);
        var lastSubscribe = bodies.FindLastIndex(b => b is Subscribe);
        Assert.That(lastSubscribe, Is.GreaterThan(lastDeclare));
    }

    [Test]
    public async Task Repeated_equal_DeclareTopic_is_sent_and_replayed_once()
    {
        await using var broker = new MiniBroker();
        await using var client = new ArteriaClient(new ClientOptions
        {
            Connection = new ConnectionOptions { Host = "127.0.0.1", Port = broker.Port, Name = "topic-dedup", Token = "test" },
            ReconnectMin = TimeSpan.FromMilliseconds(10),
            ReconnectMax = TimeSpan.FromMilliseconds(50),
        });
        await client.StartAsync(TimeSpan.FromSeconds(5));
        await client.DeclareTopicAsync("T", 2, 10, 20, 30);
        await client.DeclareTopicAsync("T", 2, 10, 20, 30);
        await client.DeclareTopicAsync("T", 2, 10, 20, 30);
        Assert.That(broker.Received.Select(f => f.Body).OfType<DeclareTopic>().Count(), Is.EqualTo(1));

        var concurrent = Enumerable.Range(0, 5)
            .Select(_ => client.DeclareTopicAsync("C"))
            .ToArray();
        await Task.WhenAll(concurrent).WaitAsync(TimeSpan.FromSeconds(5));
        Assert.That(broker.Received.Select(f => f.Body).OfType<DeclareTopic>().Count(t => t.Name == "C"), Is.EqualTo(1));

        broker.DropConnection(0);
        await broker.WaitAsync(
            () => broker.ConnectionCount >= 2
                && client.IsConnected
                && broker.Received.Select(f => f.Body).OfType<DeclareTopic>().Count() >= 4,
            "topic replay");
        await Task.Delay(100);
        var topics = broker.Received.Select(f => f.Body).OfType<DeclareTopic>().ToList();
        Assert.That(topics.Count, Is.EqualTo(4));
        Assert.That(topics.Count(t => t.Name == "T"), Is.EqualTo(2));
        Assert.That(topics.Count(t => t.Name == "C"), Is.EqualTo(2));
        Assert.That(topics.Where(t => t.Name == "T")
            .All(t => t.Partitions == 2 && t.MaxBytes == 10 && t.MaxAgeMs == 20 && t.MinAgeMs == 30), Is.True);
    }

    [Test]
    public async Task Refused_declaration_during_replay_is_forgotten_and_setup_retries()
    {
        await using var broker = new MiniBroker();
        await using var client = new ArteriaClient(new ClientOptions
        {
            Connection = new ConnectionOptions { Host = "127.0.0.1", Port = broker.Port, Name = "replay-refused", Token = "test" },
            ReconnectMin = TimeSpan.FromMilliseconds(10),
            ReconnectMax = TimeSpan.FromMilliseconds(50),
        });
        await client.StartAsync(TimeSpan.FromSeconds(5));
        await client.DeclareTopicAsync("Bad");
        await client.DeclareTopicAsync("Good");
        broker.RefuseDeclareTopicName = "Bad";
        broker.DropConnection(0);
        await broker.WaitAsync(
            () => broker.ConnectionCount >= 3 && client.IsConnected,
            "reconnect after refused replay",
            10_000);
        await Task.Delay(100);
        var topics = broker.Received.Select(f => f.Body).OfType<DeclareTopic>().ToList();
        Assert.That(topics.Count(t => t.Name == "Bad"), Is.EqualTo(2));
        Assert.That(topics.Count(t => t.Name == "Good"), Is.EqualTo(3));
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

    private static async Task<bool> FailsWithBrokerException(Task task)
    {
        try
        {
            await task.WaitAsync(TimeSpan.FromSeconds(5));
            return false;
        }
        catch (BrokerException)
        {
            return true;
        }
    }

    [Test]
    public async Task Pong_write_does_not_block_read_loop()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        var startTraffic = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseServer = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var delivered = new TaskCompletionSource<Delivery>(TaskCreationOptions.RunContinuationsAsynchronously);
        var server = Task.Run(async () =>
        {
            try
            {
                using var tcp = await listener.AcceptTcpClientAsync();
                var stream = tcp.GetStream();
                var inbox = new List<byte>();
                var chunk = new byte[65536];
                Frame? hello = null;
                while (hello is null)
                {
                    var got = await stream.ReadAsync(chunk);
                    if (got == 0)
                    {
                        return;
                    }
                    inbox.AddRange(chunk.AsSpan(0, got).ToArray());
                    var bytes = inbox.ToArray();
                    var n = WireCodec.FrameLen(bytes, bytes.Length, WireConstants.MaxPreauthFrame);
                    if (n is not null)
                    {
                        hello = WireCodec.DecodeAt(bytes, 0, n.Value);
                        inbox.RemoveRange(0, n.Value);
                    }
                }
                await stream.WriteAsync(WireCodec.Encode(new Frame(
                    hello.Corr,
                    new Welcome(WireConstants.Version, 0, 16_777_216u, 8u, 10_000u))));
                await startTraffic.Task;
                // Do not read from the client, so its large publish write holds the write lock.
                await stream.WriteAsync(WireCodec.Encode(new Frame(99, new Ping())));
                var delivery = new Delivery(1, "sub", "T", 0, 0, 1, 1, Id.New(), "",
                    Array.Empty<Header>(), Array.Empty<byte>());
                await stream.WriteAsync(WireCodec.Encode(new Frame(0, new Deliver(delivery))));
                await releaseServer.Task;
            }
            catch
            {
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
            Name = "pong-loop-test",
            Token = "test",
            WriteTimeout = TimeSpan.FromSeconds(5),
        };
        await using var connection = await Connection.ConnectAsync(options);
        connection.OnDelivery = d => delivered.TrySetResult(d);
        var huge = new Message("T", "", Id.New(), Array.Empty<Header>(), new byte[8_000_000]);
        var blockedSend = connection.SendAsync(new Publish(new[] { huge }));
        await Task.Delay(100);
        startTraffic.TrySetResult();
        var got = await delivered.Task.WaitAsync(TimeSpan.FromSeconds(2));
        Assert.That(got.Tag, Is.EqualTo(1));
        releaseServer.TrySetResult();
        try { await blockedSend.WaitAsync(TimeSpan.FromSeconds(5)); } catch { }
        await connection.DisposeAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(5));
        await server.WaitAsync(TimeSpan.FromSeconds(5));
    }

    [Test]
    public async Task Client_ping_watchdog_runs_when_broker_heartbeat_zero_and_fails_without_pong()
    {
        await using var broker = new MiniBroker { HeartbeatMs = 0 };
        var options = new ConnectionOptions
        {
            Host = "127.0.0.1",
            Port = broker.Port,
            Name = "ping-watchdog",
            Token = "test",
            ClientHeartbeatInterval = TimeSpan.FromMilliseconds(60),
            ClientHeartbeatTimeout = TimeSpan.FromMilliseconds(200),
        };
        await using var connection = await Connection.ConnectAsync(options);
        await broker.WaitAsync(
            () => broker.Received.Select(f => f.Body).OfType<Ping>().Count() >= 2,
            "client pings");
        Assert.That(connection.IsOpen, Is.True);
        await connection.PingAsync().WaitAsync(TimeSpan.FromSeconds(2));
        broker.SuppressPong = true;
        var closed = await connection.Closed.WaitAsync(TimeSpan.FromSeconds(3));
        Assert.That(closed, Is.InstanceOf<BrokerException>());
        Assert.That(closed.Message, Does.Contain("PONG"));
        Assert.That(connection.IsOpen, Is.False);
    }

    [Test]
    public async Task Client_ping_watchdog_is_inactive_when_broker_heartbeat_enabled()
    {
        await using var broker = new MiniBroker { HeartbeatMs = 10_000 };
        var options = new ConnectionOptions
        {
            Host = "127.0.0.1",
            Port = broker.Port,
            Name = "ping-inactive",
            Token = "test",
            ClientHeartbeatInterval = TimeSpan.FromMilliseconds(40),
            ClientHeartbeatTimeout = TimeSpan.FromMilliseconds(100),
        };
        await using var connection = await Connection.ConnectAsync(options);
        await Task.Delay(250);
        Assert.That(broker.Received.Select(f => f.Body).OfType<Ping>().Count(), Is.Zero);
        Assert.That(connection.IsOpen, Is.True);
    }

    [Test]
    public async Task Client_reconnects_after_client_ping_watchdog_failure()
    {
        await using var broker = new MiniBroker { HeartbeatMs = 0, SuppressPong = true };
        await using var client = new ArteriaClient(new ClientOptions
        {
            Connection = new ConnectionOptions
            {
                Host = "127.0.0.1",
                Port = broker.Port,
                Name = "ping-recover",
                Token = "test",
                ClientHeartbeatInterval = TimeSpan.FromMilliseconds(60),
                ClientHeartbeatTimeout = TimeSpan.FromMilliseconds(150),
            },
            ReconnectMin = TimeSpan.FromMilliseconds(20),
            ReconnectMax = TimeSpan.FromMilliseconds(50),
        });
        await client.StartAsync(TimeSpan.FromSeconds(5));
        await broker.WaitAsync(() => broker.ConnectionCount >= 2, "reconnect after ping failure");
    }

    [Test]
    public async Task Reconnect_fails_publishes_queued_on_lost_connection_and_reuses_new_window()
    {
        await using var broker = new MiniBroker
        {
            HoldPublishes = true,
            ConfirmAfterPublishes = 1000,
            MaxInflight = 1,
        };
        await using var client = new ArteriaClient(new ClientOptions
        {
            Connection = new ConnectionOptions
            {
                Host = "127.0.0.1",
                Port = broker.Port,
                Name = "publish-window",
                Token = "test",
            },
            ReconnectMin = TimeSpan.FromMilliseconds(20),
            ReconnectMax = TimeSpan.FromMilliseconds(50),
        });
        await client.StartAsync(TimeSpan.FromSeconds(5));

        var first = client.PublishAsync("T", Encoding.UTF8.GetBytes("old-1"));
        await broker.WaitAsync(() => broker.Published.Count == 1, "first publish");
        var queued = client.PublishAsync("T", Encoding.UTF8.GetBytes("old-2"));
        await Task.Delay(100);
        Assert.That(queued.IsCompleted, Is.False);

        broker.DropConnection(0);
        Assert.That(await FailsWithBrokerException(first), Is.True);
        Assert.That(await FailsWithBrokerException(queued), Is.True);
        await broker.WaitAsync(
            () => broker.ConnectionCount >= 2 && client.IsConnected, "reconnect");

        broker.HoldPublishes = false;
        broker.ConfirmAfterPublishes = 1;
        var fresh = await Task.WhenAll(
                client.PublishAsync("T", Encoding.UTF8.GetBytes("new-1")),
                client.PublishAsync("T", Encoding.UTF8.GetBytes("new-2")))
            .WaitAsync(TimeSpan.FromSeconds(5));
        Assert.That(fresh.All(o => o.Code == 0), Is.True);
        Assert.That(
            broker.Published.Select(m => Encoding.UTF8.GetString(m.Body)),
            Is.EqualTo(new[] { "old-1", "new-1", "new-2" }));
    }

    [Test]
    public async Task Single_node_close_busy_after_healthy_period_backs_off()
    {
        await using var broker = new MiniBroker { HeartbeatMs = 10_000 };
        await using var client = new ArteriaClient(new ClientOptions
        {
            Connection = new ConnectionOptions
            {
                Host = "127.0.0.1",
                Port = broker.Port,
                Name = "busy-backoff",
                Token = "test",
            },
            ReconnectMin = TimeSpan.FromMilliseconds(300),
            ReconnectMax = TimeSpan.FromMilliseconds(600),
        });
        await client.StartAsync(TimeSpan.FromSeconds(5));
        await Task.Delay(5_200);
        var watch = System.Diagnostics.Stopwatch.StartNew();
        await broker.SendCloseAsync(0, Code.Busy, "busy");
        await broker.WaitAsync(() => broker.ConnectionCount >= 2, "reconnect after busy");
        watch.Stop();
        Assert.That(
            watch.ElapsedMilliseconds,
            Is.GreaterThanOrEqualTo(150),
            $"expected reconnect backoff after CLOSE(Busy), reconnected in {watch.ElapsedMilliseconds}ms");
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
