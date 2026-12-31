using System.Net;
using System.Net.Sockets;
using Arteria.Wire;

namespace Arteria.Client.CSharp.Tests;

/// <summary>Small loopback broker used by the C# client tests.</summary>
public sealed class MiniBroker : IAsyncDisposable
{
    private readonly TcpListener _listener;
    private readonly CancellationTokenSource _stop = new();
    private readonly SemaphoreSlim _writeLock = new(1, 1);
    private readonly List<TcpClient> _clients = new();
    private readonly List<NetworkStream> _streams = new();
    private NetworkStream? _stream;
    private readonly Task _acceptLoop;
    private readonly bool _rejectFirst;
    private int _accepted;
    private readonly List<Frame> _heldPublishes = new();
    private ulong _nextOffset;

    public int Port { get; }
    public List<Frame> Received { get; } = new();
    public List<int> FrameSizes { get; } = new();
    public List<Message> Published { get; } = new();
    public List<ulong> Acked { get; } = new();
    public List<(ulong Tag, bool Dead, string Reason)> Nacked { get; } = new();
    public bool HoldPublishes { get; set; }
    public int ConfirmAfterPublishes { get; set; } = 1;
    public int RejectedCount { get; private set; }
    public uint MaxFrame { get; set; } = 1_048_576u;
    public uint MaxInflight { get; set; } = 8u;
    public uint HeartbeatMs { get; set; } = 10_000u;
    public Frame? TrailingAfterWelcome { get; set; }
    public bool RefuseFirstDeclareTopic { get; set; }
    private int _declareRefused;

    public int ConnectionCount
    {
        get
        {
            lock (_streams)
            {
                return _streams.Count;
            }
        }
    }

    public MiniBroker(bool rejectFirst = false)
    {
        _rejectFirst = rejectFirst;
        _listener = new TcpListener(IPAddress.Loopback, 0);
        _listener.Start();
        Port = ((IPEndPoint)_listener.LocalEndpoint).Port;
        _acceptLoop = Task.Run(AcceptLoopAsync);
    }

    private async Task AcceptLoopAsync()
    {
        while (!_stop.IsCancellationRequested)
        {
            TcpClient tcp;
            try
            {
                tcp = await _listener.AcceptTcpClientAsync(_stop.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (ObjectDisposedException)
            {
                break;
            }
            tcp.NoDelay = true;
            var number = Interlocked.Increment(ref _accepted);
            lock (_clients)
            {
                _clients.Add(tcp);
            }
            lock (_streams)
            {
                _streams.Add(tcp.GetStream());
            }
            _ = Task.Run(() => HandleClientAsync(tcp, number == 1 && _rejectFirst));
        }
    }

    private async Task HandleClientAsync(TcpClient tcp, bool reject)
    {
        try
        {
            var stream = tcp.GetStream();
            var inbox = new List<byte>();
            var chunk = new byte[65536];
            while (!_stop.IsCancellationRequested)
            {
                while (true)
                {
                    var bytes = inbox.ToArray();
                    var n = WireCodec.FrameLen(bytes, bytes.Length, 1_048_576);
                    if (n is null)
                    {
                        break;
                    }
                    var frame = WireCodec.DecodeAt(bytes, 0, n.Value);
                    inbox.RemoveRange(0, n.Value);
                    lock (Received)
                    {
                        FrameSizes.Add(WireCodec.Encode(frame).Length);
                    }
                    if (reject && frame.Body is Hello)
                    {
                        RejectedCount++;
                        await SendAsync(stream, new Frame(frame.Corr,
                            new Close((ushort)Code.Busy, "broker busy"))).ConfigureAwait(false);
                        tcp.Dispose();
                        return;
                    }
                    _stream = stream;
                    await DispatchAsync(stream, frame).ConfigureAwait(false);
                }
                var got = await stream.ReadAsync(chunk, _stop.Token).ConfigureAwait(false);
                if (got == 0)
                {
                    break;
                }
                inbox.AddRange(chunk.AsSpan(0, got).ToArray());
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (IOException)
        {
        }
        catch (ObjectDisposedException)
        {
        }
    }

    private async Task DispatchAsync(NetworkStream stream, Frame frame)
    {
        lock (Received)
        {
            Received.Add(frame);
        }
        switch (frame.Body)
        {
            case Hello:
                var welcome = new Frame(frame.Corr,
                    new Welcome(WireConstants.Version, 0, MaxFrame, MaxInflight, HeartbeatMs));
                if (TrailingAfterWelcome is Frame extra)
                {
                    var first = WireCodec.Encode(welcome);
                    var second = WireCodec.Encode(extra);
                    await SendRawAsync(stream, first.Concat(second).ToArray()).ConfigureAwait(false);
                }
                else
                {
                    await SendAsync(stream, welcome).ConfigureAwait(false);
                }
                break;
            case DeclareTopic topic when RefuseFirstDeclareTopic && Volatile.Read(ref _declareRefused) == 0:
                Interlocked.Exchange(ref _declareRefused, 1);
                await SendAsync(stream, new Frame(frame.Corr, new Error(Code.Conflict, "exists"))).ConfigureAwait(false);
                break;
            case DeclareTopic or DeclareSubscription or Subscribe or Unsubscribe or Extend:
                await SendAsync(stream, new Frame(frame.Corr, new Ok())).ConfigureAwait(false);
                break;
            case Publish publish:
                lock (Published)
                {
                    Published.AddRange(publish.Messages);
                }
                if (HoldPublishes)
                {
                    lock (_heldPublishes)
                    {
                        _heldPublishes.Add(frame);
                        if (_heldPublishes.Count < ConfirmAfterPublishes)
                        {
                            break;
                        }
                        var held = _heldPublishes.ToList();
                        _heldPublishes.Clear();
                        var offset = _nextOffset;
                        foreach (var heldFrame in held)
                        {
                            if (heldFrame.Body is Publish heldPublish)
                            {
                                var outcomes = heldPublish.Messages.Select((_, i) => new Outcome(0, 0, offset + (ulong)i)).ToList();
                                offset += (ulong)heldPublish.Messages.Count;
                                _nextOffset = offset;
                                _ = SendConfirmAsync(stream, heldFrame.Corr, outcomes);
                            }
                        }
                    }
                }
                else
                {
                    var offset = _nextOffset;
                    var outcomes = publish.Messages.Select((_, i) => new Outcome(0, 0, offset + (ulong)i)).ToList();
                    _nextOffset = offset + (ulong)publish.Messages.Count;
                    await SendAsync(stream, new Frame(frame.Corr, new Confirm(outcomes))).ConfigureAwait(false);
                }
                break;
            case Ack ack:
                lock (Acked)
                {
                    Acked.AddRange(ack.Tags);
                }
                break;
            case Nack nack:
                lock (Nacked)
                {
                    Nacked.Add((nack.Tag, nack.Action == Arteria.Wire.Action.Dead, nack.Reason));
                }
                break;
            case Ping:
                await SendAsync(stream, new Frame(frame.Corr, new Pong())).ConfigureAwait(false);
                break;
            case Close:
                await SendAsync(stream, new Frame(frame.Corr, new Close(0, ""))).ConfigureAwait(false);
                break;
        }
    }

    private async Task SendConfirmAsync(NetworkStream stream, uint corr, IReadOnlyList<Outcome> outcomes)
    {
        await Task.Yield();
        await SendAsync(stream, new Frame(corr, new Confirm(outcomes))).ConfigureAwait(false);
    }

    public async Task SendDeliveryAsync(Delivery delivery) => await SendDeliveryAsync(delivery, -1).ConfigureAwait(false);

    public async Task SendDeliveryAsync(Delivery delivery, int connection)
    {
        NetworkStream stream;
        lock (_streams)
        {
            stream = connection < 0 ? _streams[^1] : _streams[connection];
        }
        await SendAsync(stream, new Frame(0, new Deliver(delivery))).ConfigureAwait(false);
    }

    public void DropConnection(int connection)
    {
        TcpClient tcp;
        lock (_clients)
        {
            tcp = _clients[connection];
        }
        tcp.Dispose();
    }

    private async Task SendAsync(NetworkStream stream, Frame frame) =>
        await SendRawAsync(stream, WireCodec.Encode(frame)).ConfigureAwait(false);

    private async Task SendRawAsync(NetworkStream stream, byte[] bytes)
    {
        await _writeLock.WaitAsync().ConfigureAwait(false);
        try
        {
            await stream.WriteAsync(bytes).ConfigureAwait(false);
        }
        finally
        {
            _writeLock.Release();
        }
    }

    public async Task WaitAsync(Func<bool> condition, string what, int timeoutMs = 10_000)
    {
        var until = DateTime.UtcNow.AddMilliseconds(timeoutMs);
        while (!condition())
        {
            if (DateTime.UtcNow > until)
            {
                throw new TimeoutException($"timed out waiting for {what}");
            }
            await Task.Delay(20).ConfigureAwait(false);
        }
    }

    public async ValueTask DisposeAsync()
    {
        _stop.Cancel();
        _listener.Stop();
        lock (_clients)
        {
            foreach (var c in _clients)
            {
                try { c.Dispose(); } catch { }
            }
            _clients.Clear();
        }
        try { await _acceptLoop.ConfigureAwait(false); } catch { }
        _stop.Dispose();
    }
}
