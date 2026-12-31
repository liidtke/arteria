using System.Collections.Concurrent;
using System.IO;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography.X509Certificates;
using Arteria.Wire;

namespace Arteria;

/// <summary>Connection settings for one broker node.</summary>
public sealed class ConnectionOptions
{
    public string Host { get; set; } = "127.0.0.1";
    public int Port { get; set; } = 5680;
    public string Name { get; set; } = "arteria-client";
    public string Token { get; set; } = "";
    /// <summary>Connect with TLS 1.3 (the broker's <c>[tls]</c> listener).</summary>
    public bool Tls { get; set; } = false;
    /// <summary>PEM trust anchors for verifying the broker certificate; empty uses the OS trust store.</summary>
    public string CaFile { get; set; } = "";
    /// <summary>Certificate server name when it differs from <see cref="Host"/>.</summary>
    public string ServerName { get; set; } = "";
    public TimeSpan ConnectTimeout { get; set; } = TimeSpan.FromSeconds(5);
    public TimeSpan WriteTimeout { get; set; } = TimeSpan.FromSeconds(10);

    public static ConnectionOptions Default => new();

    public ConnectionOptions Clone() => new()
    {
        Host = Host,
        Port = Port,
        Name = Name,
        Token = Token,
        Tls = Tls,
        CaFile = CaFile,
        ServerName = ServerName,
        ConnectTimeout = ConnectTimeout,
        WriteTimeout = WriteTimeout,
    };
}

/// <summary>Options for the reconnecting Arteria client.</summary>
public sealed class ClientOptions
{
    public ConnectionOptions Connection { get; set; } = ConnectionOptions.Default;
    public IList<string> Nodes { get; set; } = new List<string>();
    public TimeSpan ReconnectMin { get; set; } = TimeSpan.FromMilliseconds(200);
    public TimeSpan ReconnectMax { get; set; } = TimeSpan.FromSeconds(10);
    public int MaxBatch { get; set; } = 256;
    public Action<string>? Log { get; set; } = null;

    public static ClientOptions Default => new();
}

public static class Nodes
{
    public static (string Host, int Port) Parse(string node)
    {
        var i = node.LastIndexOf(':');
        if (i > 0 && int.TryParse(node[(i + 1)..], out var port) && port > 0 && port < 65536)
        {
            return (node[..i], port);
        }
        throw new ArgumentException($"node '{node}' must be host:port", nameof(node));
    }

    public static IReadOnlyList<(string Host, int Port)> OfOptions(ClientOptions options)
    {
        if (options.Nodes.Count == 0)
        {
            return new[] { (options.Connection.Host, options.Connection.Port) };
        }
        return options.Nodes.Select(Parse).ToList();
    }
}

/// <summary>The broker refused a request, or the connection failed.</summary>
public sealed class BrokerException : Exception
{
    public Code Code { get; }

    public BrokerException(Code code, string text) : base(text)
    {
        Code = code;
    }
}

/// <summary>Throw from a subscribe handler to dead-letter instead of retrying.</summary>
public class DeadLetterException : Exception
{
    public DeadLetterException(string reason) : base(reason)
    {
        Reason = reason;
    }

    public string Reason { get; }
}

public sealed record Session(uint MaxFrame, uint MaxInflight, TimeSpan Heartbeat);

/// <summary>
/// One TCP connection to the broker. Requests are matched to replies by correlation id; the
/// broker's PINGs are answered, and the connection fails after three heartbeats without a frame.
/// </summary>
public sealed class Connection : IAsyncDisposable
{
    private readonly TcpClient _client;
    private readonly Stream _stream;
    private readonly Session _session;
    private readonly TimeSpan _writeTimeout;
    private readonly byte[] _initial;
    private readonly ConcurrentDictionary<uint, TaskCompletionSource<Body>> _pending = new();
    private readonly SemaphoreSlim _writeLock = new(1, 1);
    private readonly SemaphoreSlim _publishWindow;
    private readonly CancellationTokenSource _stop = new();
    private readonly TaskCompletionSource<Exception> _closed = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private uint _nextCorr;
    private Action<Delivery> _onDelivery = _ => { };
    private Action<Code, string> _onError = (_, _) => { };

    private Connection(TcpClient client, Stream stream, Session session, TimeSpan writeTimeout, byte[] initial)
    {
        _client = client;
        _stream = stream;
        _session = session;
        _writeTimeout = writeTimeout;
        _initial = initial;
        var max = Math.Max(1, checked((int)session.MaxInflight));
        _publishWindow = new SemaphoreSlim(max, max);
    }

    public Session Session => _session;
    public Task<Exception> Closed => _closed.Task;
    public bool IsOpen => !_closed.Task.IsCompleted;
    internal SemaphoreSlim PublishWindow => _publishWindow;
    internal CancellationToken StopToken => _stop.Token;

    public Action<Delivery> OnDelivery
    {
        set => _onDelivery = value ?? (_ => { });
    }

    public Action<Code, string> OnError
    {
        set => _onError = value ?? ((_, _) => { });
    }

    private void Fail(Exception e)
    {
        if (!_closed.TrySetResult(e))
        {
            return;
        }
        _stop.Cancel();
        foreach (var pair in _pending)
        {
            if (_pending.TryRemove(pair.Key, out var tcs))
            {
                tcs.TrySetException(e);
            }
        }
        try { _stream.Dispose(); } catch { }
        try { _client.Dispose(); } catch { }
    }

    private async Task WriteAsync(Frame frame)
    {
        var bytes = WireCodec.Encode(frame);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(_stop.Token);
        if (_writeTimeout > TimeSpan.Zero)
        {
            timeout.CancelAfter(_writeTimeout);
        }
        try
        {
            await _writeLock.WaitAsync(timeout.Token).ConfigureAwait(false);
            try
            {
                await _stream.WriteAsync(bytes, 0, bytes.Length, timeout.Token).ConfigureAwait(false);
            }
            finally
            {
                _writeLock.Release();
            }
        }
        catch (OperationCanceledException) when (!_stop.IsCancellationRequested)
        {
            throw new BrokerException(Code.Protocol, "write timed out");
        }
    }

    private async Task DispatchAsync(Frame frame)
    {
        switch (frame.Body)
        {
            case Ping:
                await WriteAsync(new Frame(frame.Corr, new Pong())).ConfigureAwait(false);
                break;
            case Deliver d:
                _onDelivery(d.Delivery);
                break;
            case Close c when frame.Corr == 0:
                Fail(new BrokerException((Code)c.Code, $"broker closed the connection: {c.Text}"));
                break;
            default:
                if (_pending.TryRemove(frame.Corr, out var tcs))
                {
                    tcs.TrySetResult(frame.Body);
                }
                else if (frame.Body is Error error)
                {
                    _onError(error.Code, error.Text);
                }
                break;
        }
    }

    private async Task ReadLoopAsync()
    {
        var initialLength = _initial.Length;
        var buf = new byte[Math.Max(65536, initialLength)];
        if (initialLength > 0)
        {
            Buffer.BlockCopy(_initial, 0, buf, 0, initialLength);
        }
        var start = 0;
        var count = initialLength;
        var silence = _session.Heartbeat > TimeSpan.Zero ? _session.Heartbeat * 3.0 : TimeSpan.Zero;
        try
        {
            while (!_stop.IsCancellationRequested)
            {
                var n = WireCodec.FrameLenAt(buf, start, count - start, _session.MaxFrame);
                if (n is not null)
                {
                    var frame = WireCodec.DecodeAt(buf, start, n.Value);
                    start += n.Value;
                    await DispatchAsync(frame).ConfigureAwait(false);
                    continue;
                }
                if (start > 0)
                {
                    var live = count - start;
                    if (live > 0)
                    {
                        Buffer.BlockCopy(buf, start, buf, 0, live);
                    }
                    start = 0;
                    count = live;
                }
                if (count == buf.Length)
                {
                    Array.Resize(ref buf, buf.Length * 2);
                }
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(_stop.Token);
                if (silence > TimeSpan.Zero)
                {
                    timeout.CancelAfter(silence);
                }
                var got = await _stream.ReadAsync(buf.AsMemory(count), timeout.Token).ConfigureAwait(false);
                if (got == 0)
                {
                    throw new BrokerException(Code.Protocol, "broker closed the connection");
                }
                count += got;
            }
        }
        catch (OperationCanceledException) when (!_stop.IsCancellationRequested)
        {
            Fail(new BrokerException(Code.Protocol, "no frame from the broker in three heartbeats"));
        }
        catch (Exception e)
        {
            Fail(e);
        }
    }

    private void Start()
    {
        _ = Task.Run(ReadLoopAsync);
    }

    /// <summary>
    /// Writes <paramref name="body"/> as a request and returns a task for its reply. Awaiting the
    /// outer task waits only until the frame is written; awaiting the inner task waits for the
    /// broker's reply.
    /// </summary>
    public async Task<Task<Body>> SendRequestAsync(Body body)
    {
        if (_closed.Task.IsCompleted)
        {
            throw _closed.Task.Result;
        }
        uint corr;
        do
        {
            corr = Interlocked.Increment(ref _nextCorr);
        } while (corr == 0);
        var tcs = new TaskCompletionSource<Body>(TaskCreationOptions.RunContinuationsAsynchronously);
        _pending[corr] = tcs;
        if (_closed.Task.IsCompleted)
        {
            var closedError = _closed.Task.Result;
            _pending.TryRemove(corr, out _);
            tcs.TrySetException(closedError);
            throw closedError;
        }
        try
        {
            await WriteAsync(new Frame(corr, body)).ConfigureAwait(false);
        }
        catch (Exception e)
        {
            _pending.TryRemove(corr, out _);
            Fail(e);
            throw;
        }

        return ReplyAsync(tcs);
    }

    private async Task<Body> ReplyAsync(TaskCompletionSource<Body> tcs)
    {
        var body = await tcs.Task.ConfigureAwait(false);
        if (body is Error error)
        {
            throw new BrokerException(error.Code, error.Text);
        }
        return body;
    }

    public async Task<Body> RequestAsync(Body body)
    {
        var reply = await SendRequestAsync(body).ConfigureAwait(false);
        return await reply.ConfigureAwait(false);
    }

    public async Task SendAsync(Body body)
    {
        if (_closed.Task.IsCompleted)
        {
            throw _closed.Task.Result;
        }
        try
        {
            await WriteAsync(new Frame(0, body)).ConfigureAwait(false);
        }
        catch (Exception e)
        {
            Fail(e);
            throw;
        }
    }

    public async Task PingAsync()
    {
        var reply = await RequestAsync(new Ping()).ConfigureAwait(false);
        if (reply is not Pong)
        {
            throw new BrokerException(Code.Protocol, $"expected PONG, got {reply.GetType().Name}");
        }
    }

    public async Task CloseAsync()
    {
        if (IsOpen)
        {
            try
            {
                _ = await RequestAsync(new Close(0, "")).WaitAsync(TimeSpan.FromSeconds(5)).ConfigureAwait(false);
            }
            catch
            {
            }
        }
        Fail(new BrokerException(Code.Protocol, "connection closed"));
        await Task.CompletedTask.ConfigureAwait(false);
    }

    public ValueTask DisposeAsync() => new(CloseAsync());

    private static async Task<Stream> OpenTlsStreamAsync(NetworkStream network, ConnectionOptions options, CancellationToken cancel)
    {
        var targetHost = string.IsNullOrEmpty(options.ServerName) ? options.Host : options.ServerName;
        var sslOptions = new SslClientAuthenticationOptions
        {
            TargetHost = targetHost,
            EnabledSslProtocols = SslProtocols.Tls13,
        };
        if (!string.IsNullOrEmpty(options.CaFile))
        {
            var roots = new X509Certificate2Collection();
            roots.ImportFromPemFile(options.CaFile);
            sslOptions.RemoteCertificateValidationCallback = (_, cert, _, errors) =>
            {
                if (cert is null || (errors & SslPolicyErrors.RemoteCertificateNameMismatch) != SslPolicyErrors.None)
                {
                    return false;
                }
                using var chain = new X509Chain();
                chain.ChainPolicy.TrustMode = X509ChainTrustMode.CustomRootTrust;
                chain.ChainPolicy.RevocationMode = X509RevocationMode.NoCheck;
                chain.ChainPolicy.CustomTrustStore.AddRange(roots);
                using var leaf = new X509Certificate2(cert);
                return chain.Build(leaf);
            };
        }
        var ssl = new SslStream(network, false);
        try
        {
            await ssl.AuthenticateAsClientAsync(sslOptions, cancel).ConfigureAwait(false);
            return ssl;
        }
        catch
        {
            ssl.Dispose();
            throw new IOException("TLS handshake with the broker failed");
        }
    }

    public static async Task<Connection> ConnectAsync(ConnectionOptions options, CancellationToken cancel = default)
    {
        var client = new TcpClient { NoDelay = true };
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancel);
            timeout.CancelAfter(options.ConnectTimeout);
            await client.ConnectAsync(options.Host, options.Port, timeout.Token).ConfigureAwait(false);
            Stream stream = options.Tls
                ? await OpenTlsStreamAsync(client.GetStream(), options, timeout.Token).ConfigureAwait(false)
                : client.GetStream();
            var hello = WireCodec.Encode(new Frame(1, new Hello(WireConstants.Version, 0, options.Name, options.Token)));
            await stream.WriteAsync(hello, timeout.Token).ConfigureAwait(false);

            var buf = new byte[(int)WireConstants.MaxPreauthFrame];
            var count = 0;
            Frame? frame = null;
            var consumed = 0;
            while (frame is null)
            {
                var n = WireCodec.FrameLen(buf, count, WireConstants.MaxPreauthFrame);
                if (n is not null)
                {
                    frame = WireCodec.DecodeAt(buf, 0, n.Value);
                    consumed = n.Value;
                    break;
                }
                var got = await stream.ReadAsync(buf.AsMemory(count), timeout.Token).ConfigureAwait(false);
                if (got == 0)
                {
                    throw new BrokerException(Code.Protocol, "broker closed the connection during HELLO");
                }
                count += got;
            }

            switch (frame.Body)
            {
                case Welcome welcome:
                    var session = new Session(
                        welcome.MaxFrame,
                        welcome.MaxInflight,
                        TimeSpan.FromMilliseconds(welcome.HeartbeatMs));
                    var trailing = new byte[count - consumed];
                    if (trailing.Length > 0)
                    {
                        Buffer.BlockCopy(buf, consumed, trailing, 0, trailing.Length);
                    }
                    var c = new Connection(client, stream, session, options.WriteTimeout, trailing);
                    c.Start();
                    return c;
                case Error error:
                    throw new BrokerException(error.Code, error.Text);
                case Close close:
                    var code = Enum.IsDefined(typeof(Code), close.Code) ? (Code)close.Code : Code.Protocol;
                    throw new BrokerException(code, $"broker closed the connection: {close.Text}");
                default:
                    throw new BrokerException(Code.Protocol, $"expected WELCOME, got {frame.Body.GetType().Name}");
            }
        }
        catch
        {
            client.Dispose();
            throw;
        }
    }
}
