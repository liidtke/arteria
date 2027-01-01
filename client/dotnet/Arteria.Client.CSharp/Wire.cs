using System.Buffers.Binary;
using System.IO;
using System.Net;
using System.Text;

namespace Arteria.Wire;

public static class WireConstants
{
    public const ushort Version = 1;
    public const ulong FeaturePeer = 1;
    public const int HeaderLen = 9;
    public const uint MaxPreauthFrame = 65536;
    public const int MaxShort = 65535;
}

public enum Code : ushort
{
    Protocol = 1,
    UnsupportedVersion = 2,
    Unauthorized = 3,
    Denied = 4,
    UnknownTopic = 5,
    UnknownSubscription = 6,
    Conflict = 7,
    Full = 8,
    TooLarge = 9,
    Invalid = 10,
    UnknownTag = 11,
    ShuttingDown = 12,
    Internal = 13,
    Busy = 14,
}

public sealed class WireException : Exception
{
    public Code Code { get; }

    public WireException(Code code, string text) : base(text)
    {
        Code = code;
    }
}

/// <summary>A message id: 16 bytes, Hi then Lo big-endian (a UUID in network byte order).</summary>
public readonly record struct Id(ulong Hi, ulong Lo)
{
    public static Id OfGuid(Guid g)
    {
        Span<byte> b = stackalloc byte[16];
        g.TryWriteBytes(b, bigEndian: true, out _);
        return new Id(BinaryPrimitives.ReadUInt64BigEndian(b[..8]), BinaryPrimitives.ReadUInt64BigEndian(b[8..]));
    }

    public Guid ToGuid()
    {
        Span<byte> b = stackalloc byte[16];
        BinaryPrimitives.WriteUInt64BigEndian(b[..8], Hi);
        BinaryPrimitives.WriteUInt64BigEndian(b[8..], Lo);
        return new Guid(b, bigEndian: true);
    }

    public static Id New() => OfGuid(Guid.CreateVersion7());
}

public enum Mode : byte
{
    Shared = 0,
    Ordered = 1,
}

public enum Backoff : byte
{
    Exponential = 0,
    Fixed = 1,
}

public enum Action : byte
{
    Retry = 0,
    Dead = 1,
}

/// <summary>A subscription's retry policy; 0 in any field means the broker default.</summary>
public readonly record struct Retry(ushort MaxAttempts, Backoff Backoff, uint MinMs, uint MaxMs, uint LeaseMs)
{
    public static Retry Default { get; } = new(0, Backoff.Exponential, 0, 0, 0);
}

public sealed record Header(string Key, string Value);

public sealed class Message : IEquatable<Message>
{
    public Message(string topic, string key, Id id, IReadOnlyList<Header> headers, byte[] body)
    {
        Topic = topic;
        Key = key;
        Id = id;
        Headers = headers;
        Body = body;
    }

    public string Topic { get; }
    public string Key { get; }
    public Id Id { get; }
    public IReadOnlyList<Header> Headers { get; }
    public byte[] Body { get; }

    public bool Equals(Message? other) =>
        other is not null
        && Topic == other.Topic
        && Key == other.Key
        && Id == other.Id
        && Headers.SequenceEqual(other.Headers)
        && Body.AsSpan().SequenceEqual(other.Body);

    public override bool Equals(object? obj) => Equals(obj as Message);
    public override int GetHashCode() => HashCode.Combine(Topic, Key, Id, Headers.Count, Body.Length);
}

public readonly record struct Outcome(ushort Code, ushort Partition, ulong Offset);

public sealed class Delivery : IEquatable<Delivery>
{
    public Delivery(
        ulong tag,
        string subscription,
        string topic,
        ushort partition,
        ulong offset,
        ushort attempt,
        ulong timestampMs,
        Id id,
        string key,
        IReadOnlyList<Header> headers,
        byte[] body)
    {
        Tag = tag;
        Subscription = subscription;
        Topic = topic;
        Partition = partition;
        Offset = offset;
        Attempt = attempt;
        TimestampMs = timestampMs;
        Id = id;
        Key = key;
        Headers = headers;
        Body = body;
    }

    public ulong Tag { get; }
    public string Subscription { get; }
    public string Topic { get; }
    public ushort Partition { get; }
    public ulong Offset { get; }
    public ushort Attempt { get; }
    public ulong TimestampMs { get; }
    public Id Id { get; }
    public string Key { get; }
    public IReadOnlyList<Header> Headers { get; }
    public byte[] Body { get; }

    public bool Equals(Delivery? other) =>
        other is not null
        && Tag == other.Tag
        && Subscription == other.Subscription
        && Topic == other.Topic
        && Partition == other.Partition
        && Offset == other.Offset
        && Attempt == other.Attempt
        && TimestampMs == other.TimestampMs
        && Id == other.Id
        && Key == other.Key
        && Headers.SequenceEqual(other.Headers)
        && Body.AsSpan().SequenceEqual(other.Body);

    public override bool Equals(object? obj) => Equals(obj as Delivery);
    public override int GetHashCode() => HashCode.Combine(Tag, Subscription, Topic, Partition, Offset);
}

public abstract record Body;

public sealed record Hello(ushort Version, ulong Features, string Name, string Token) : Body;
public sealed record Welcome(ushort Version, ulong Features, uint MaxFrame, uint MaxInflight, uint HeartbeatMs) : Body;
public sealed record Ok : Body;
public sealed record Error(Code Code, string Text) : Body;
public sealed record Ping : Body;
public sealed record Pong : Body;
public sealed record Close(ushort Code, string Text) : Body;
public sealed record DeclareTopic(string Name, ushort Partitions, ulong MaxBytes, ulong MaxAgeMs, ulong MinAgeMs) : Body;
public sealed record DeclareSubscription(string Name, IReadOnlyList<string> Topics, Mode Mode, Retry Retry) : Body
{
    public bool Equals(DeclareSubscription? other) =>
        other is not null
        && Name == other.Name
        && Mode == other.Mode
        && Retry == other.Retry
        && (ReferenceEquals(Topics, other.Topics)
            || (Topics is not null && other.Topics is not null && Topics.SequenceEqual(other.Topics)));

    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(Name);
        hash.Add(Mode);
        hash.Add(Retry);
        if (Topics is not null)
        {
            foreach (var topic in Topics)
            {
                hash.Add(topic);
            }
        }
        return hash.ToHashCode();
    }
}
public sealed record Publish(IReadOnlyList<Message> Messages) : Body;
public sealed record Confirm(IReadOnlyList<Outcome> Outcomes) : Body;
public sealed record Subscribe(string Subscription, uint Credit) : Body;
public sealed record Credit(string Subscription, uint Amount) : Body;
public sealed record Deliver(Delivery Delivery) : Body;
public sealed record Ack(IReadOnlyList<ulong> Tags) : Body;
public sealed record Nack(ulong Tag, Action Action, uint DelayMs, string Reason) : Body;
public sealed record Extend(ulong Tag, uint LeaseMs) : Body;
public sealed record Unsubscribe(string Subscription) : Body;
public sealed record PeerSubscribe(uint Consumer, string Subscription, uint Credit) : Body;
public sealed record PeerCredit(uint Consumer, uint Credit) : Body;
public sealed record PeerUnsubscribe(uint Consumer) : Body;
public sealed record PeerDeliver(uint Consumer, Delivery Delivery) : Body;
public sealed record PeerBlocked(uint Consumer) : Body;

public sealed record Frame(uint Corr, Body Body);

public static class WireCodec
{
    private static readonly UTF8Encoding StrictUtf8 = new(false, true);

    public static byte Kind(Body body) => body switch
    {
        Hello => 0x01,
        Welcome => 0x02,
        Ok => 0x03,
        Error => 0x04,
        Ping => 0x05,
        Pong => 0x06,
        Close => 0x07,
        DeclareTopic => 0x10,
        DeclareSubscription => 0x11,
        Publish => 0x20,
        Confirm => 0x21,
        Subscribe => 0x30,
        Credit => 0x31,
        Deliver => 0x32,
        Ack => 0x33,
        Nack => 0x34,
        Extend => 0x35,
        Unsubscribe => 0x36,
        PeerSubscribe => 0x40,
        PeerCredit => 0x41,
        PeerUnsubscribe => 0x42,
        PeerDeliver => 0x43,
        PeerBlocked => 0x44,
        _ => throw new WireException(Code.Protocol, "unknown body"),
    };

    public static byte[] Encode(Frame frame)
    {
        using var output = new MemoryStream();
        var w = new Writer(output);
        w.U32(0);
        w.U8(Kind(frame.Body));
        w.U32(frame.Corr);
        WriteBody(w, frame.Body);
        var bytes = output.ToArray();
        BinaryPrimitives.WriteUInt32BigEndian(bytes.AsSpan(), (uint)(bytes.Length - 4));
        return bytes;
    }

    public static int? FrameLenAt(byte[] buf, int offset, int length, uint maxFrame)
    {
        if (length < 4)
        {
            return null;
        }
        var len = BinaryPrimitives.ReadUInt32BigEndian(buf.AsSpan(offset, 4));
        if (len < 5)
        {
            throw new WireException(Code.Protocol, $"frame length {len} is below 5");
        }
        if (len > maxFrame)
        {
            throw new WireException(Code.TooLarge, $"frame length {len} is over {maxFrame}");
        }
        if (len > int.MaxValue - 4)
        {
            throw new WireException(Code.TooLarge, $"frame length {len} is too large");
        }
        var total = (int)len + 4;
        return length < total ? null : total;
    }

    public static int? FrameLen(byte[] buf, int count, uint maxFrame) =>
        FrameLenAt(buf, 0, count, maxFrame);

    public static Frame DecodeAt(byte[] buf, int offset, int length)
    {
        if (length < WireConstants.HeaderLen)
        {
            throw new WireException(Code.Protocol, "frame ended early");
        }
        var len = BinaryPrimitives.ReadUInt32BigEndian(buf.AsSpan(offset, 4));
        if ((long)len + 4 != length)
        {
            throw new WireException(Code.Protocol, "frame length does not match its bytes");
        }
        var k = buf[offset + 4];
        var corr = BinaryPrimitives.ReadUInt32BigEndian(buf.AsSpan(offset + 5, 4));
        var r = new Reader(buf, offset + WireConstants.HeaderLen, offset + length);
        var body = ReadBody(k, r);
        if (!r.IsDone)
        {
            throw new WireException(Code.Protocol, $"frame kind {k} has trailing bytes");
        }
        return new Frame(corr, body);
    }

    public static Frame Decode(byte[] bytes) => DecodeAt(bytes, 0, bytes.Length);

    private static void WriteDelivery(Writer w, Delivery d)
    {
        w.U64(d.Tag);
        w.Str(d.Subscription);
        w.Str(d.Topic);
        w.U16(d.Partition);
        w.U64(d.Offset);
        w.U16(d.Attempt);
        w.U64(d.TimestampMs);
        w.Id(d.Id);
        w.Str(d.Key);
        w.Headers(d.Headers);
        w.Bytes(d.Body);
    }

    private static void WriteBody(Writer w, Body body)
    {
        switch (body)
        {
            case Hello b:
                w.U16(b.Version);
                w.U64(b.Features);
                w.Str(b.Name);
                w.Str(b.Token);
                break;
            case Welcome b:
                w.U16(b.Version);
                w.U64(b.Features);
                w.U32(b.MaxFrame);
                w.U32(b.MaxInflight);
                w.U32(b.HeartbeatMs);
                break;
            case Ok or Ping or Pong:
                break;
            case Error b:
                w.U16((ushort)b.Code);
                w.Str(b.Text);
                break;
            case Close b:
                w.U16(b.Code);
                w.Str(b.Text);
                break;
            case DeclareTopic b:
                w.Str(b.Name);
                w.U16(b.Partitions);
                w.U64(b.MaxBytes);
                w.U64(b.MaxAgeMs);
                w.U64(b.MinAgeMs);
                break;
            case DeclareSubscription b:
                w.Str(b.Name);
                w.Count(b.Topics.Count);
                foreach (var topic in b.Topics)
                {
                    w.Str(topic);
                }
                w.U8((byte)b.Mode);
                w.U16(b.Retry.MaxAttempts);
                w.U8((byte)b.Retry.Backoff);
                w.U32(b.Retry.MinMs);
                w.U32(b.Retry.MaxMs);
                w.U32(b.Retry.LeaseMs);
                break;
            case Publish b:
                w.Count(b.Messages.Count);
                foreach (var m in b.Messages)
                {
                    w.Str(m.Topic);
                    w.Str(m.Key);
                    w.Id(m.Id);
                    w.Headers(m.Headers);
                    w.Bytes(m.Body);
                }
                break;
            case Confirm b:
                w.Count(b.Outcomes.Count);
                foreach (var o in b.Outcomes)
                {
                    w.U16(o.Code);
                    w.U16(o.Partition);
                    w.U64(o.Offset);
                }
                break;
            case Subscribe b:
                w.Str(b.Subscription);
                w.U32(b.Credit);
                break;
            case Credit b:
                w.Str(b.Subscription);
                w.U32(b.Amount);
                break;
            case Deliver b:
                WriteDelivery(w, b.Delivery);
                break;
            case Ack b:
                w.Count(b.Tags.Count);
                foreach (var tag in b.Tags)
                {
                    w.U64(tag);
                }
                break;
            case Nack b:
                w.U64(b.Tag);
                w.U8((byte)b.Action);
                w.U32(b.DelayMs);
                w.Str(b.Reason);
                break;
            case Extend b:
                w.U64(b.Tag);
                w.U32(b.LeaseMs);
                break;
            case Unsubscribe b:
                w.Str(b.Subscription);
                break;
            case PeerSubscribe b:
                w.U32(b.Consumer);
                w.Str(b.Subscription);
                w.U32(b.Credit);
                break;
            case PeerCredit b:
                w.U32(b.Consumer);
                w.U32(b.Credit);
                break;
            case PeerUnsubscribe b:
                w.U32(b.Consumer);
                break;
            case PeerDeliver b:
                w.U32(b.Consumer);
                WriteDelivery(w, b.Delivery);
                break;
            case PeerBlocked b:
                w.U32(b.Consumer);
                break;
            default:
                throw new WireException(Code.Protocol, "unknown body");
        }
    }

    private static Delivery ReadDelivery(Reader r) => new(
        r.U64(),
        r.Str(),
        r.Str(),
        r.U16(),
        r.U64(),
        r.U16(),
        r.U64(),
        r.Id(),
        r.Str(),
        r.Headers(),
        r.Bytes());

    private static Body ReadBody(byte k, Reader r)
    {
        switch (k)
        {
            case 0x01:
                return new Hello(r.U16(), r.U64(), r.Str(), r.Str());
            case 0x02:
                return new Welcome(r.U16(), r.U64(), r.U32(), r.U32(), r.U32());
            case 0x03:
                return new Ok();
            case 0x04:
                var code = r.U16();
                if (!Enum.IsDefined(typeof(Code), code))
                {
                    throw new WireException(Code.Protocol, $"unknown error code {code}");
                }
                return new Error((Code)code, r.Str());
            case 0x05:
                return new Ping();
            case 0x06:
                return new Pong();
            case 0x07:
                return new Close(r.U16(), r.Str());
            case 0x10:
                return new DeclareTopic(r.Str(), r.U16(), r.U64(), r.U64(), r.U64());
            case 0x11:
            {
                var name = r.Str();
                var topics = r.List(() => r.Str());
                var mode = ParseEnum<Mode>("mode", r.U8());
                var retry = new Retry(r.U16(), ParseEnum<Backoff>("backoff", r.U8()), r.U32(), r.U32(), r.U32());
                return new DeclareSubscription(name, topics, mode, retry);
            }
            case 0x20:
                return new Publish(r.List(() => new Message(r.Str(), r.Str(), r.Id(), r.Headers(), r.Bytes())));
            case 0x21:
                return new Confirm(r.List(() => new Outcome(r.U16(), r.U16(), r.U64())));
            case 0x30:
            {
                var s = r.Str();
                return new Subscribe(s, r.U32());
            }
            case 0x31:
            {
                var s = r.Str();
                return new Credit(s, r.U32());
            }
            case 0x32:
                return new Deliver(ReadDelivery(r));
            case 0x33:
                return new Ack(r.List(() => r.U64()));
            case 0x34:
            {
                var tag = r.U64();
                var action = ParseEnum<Action>("action", r.U8());
                var delay = r.U32();
                return new Nack(tag, action, delay, r.Str());
            }
            case 0x35:
            {
                var tag = r.U64();
                return new Extend(tag, r.U32());
            }
            case 0x36:
                return new Unsubscribe(r.Str());
            case 0x40:
            {
                var consumer = r.U32();
                var subscription = r.Str();
                return new PeerSubscribe(consumer, subscription, r.U32());
            }
            case 0x41:
            {
                var consumer = r.U32();
                return new PeerCredit(consumer, r.U32());
            }
            case 0x42:
                return new PeerUnsubscribe(r.U32());
            case 0x43:
            {
                var consumer = r.U32();
                return new PeerDeliver(consumer, ReadDelivery(r));
            }
            case 0x44:
                return new PeerBlocked(r.U32());
            default:
                throw new WireException(Code.Protocol, $"unknown frame kind {k}");
        }
    }

    private static T ParseEnum<T>(string what, byte value) where T : struct, Enum
    {
        if (!Enum.IsDefined(typeof(T), value))
        {
            throw new WireException(Code.Protocol, $"unknown {what} {value}");
        }
        return (T)(object)value;
    }

    private sealed class Writer
    {
        private readonly MemoryStream _out;
        private readonly byte[] _scratch = new byte[8];

        public Writer(MemoryStream output)
        {
            _out = output;
        }

        public void U8(byte v) => _out.WriteByte(v);

        public void U16(ushort v)
        {
            BinaryPrimitives.WriteUInt16BigEndian(_scratch.AsSpan(), v);
            _out.Write(_scratch, 0, 2);
        }

        public void U32(uint v)
        {
            BinaryPrimitives.WriteUInt32BigEndian(_scratch.AsSpan(), v);
            _out.Write(_scratch, 0, 4);
        }

        public void U64(ulong v)
        {
            BinaryPrimitives.WriteUInt64BigEndian(_scratch.AsSpan(), v);
            _out.Write(_scratch, 0, 8);
        }

        public void Str(string s)
        {
            var b = Encoding.UTF8.GetBytes(s);
            if (b.Length > WireConstants.MaxShort)
            {
                throw new WireException(Code.Invalid, "string is too long");
            }
            U16((ushort)b.Length);
            _out.Write(b, 0, b.Length);
        }

        public void Bytes(byte[] b)
        {
            U32((uint)b.Length);
            _out.Write(b, 0, b.Length);
        }

        public void Count(int n)
        {
            if (n > WireConstants.MaxShort)
            {
                throw new WireException(Code.Invalid, "list is too long");
            }
            U16((ushort)n);
        }

        public void Id(Id id)
        {
            U64(id.Hi);
            U64(id.Lo);
        }

        public void Headers(IReadOnlyList<Header> headers)
        {
            Count(headers.Count);
            foreach (var header in headers)
            {
                Str(header.Key);
                Str(header.Value);
            }
        }
    }

    private sealed class Reader
    {
        private readonly byte[] _buf;
        private readonly int _finish;
        private int _at;

        public Reader(byte[] buf, int start, int finish)
        {
            _buf = buf;
            _at = start;
            _finish = finish;
        }

        public bool IsDone => _at == _finish;

        public void Need(int n)
        {
            if (_finish - _at < n)
            {
                throw new WireException(Code.Protocol, "frame ended early");
            }
        }

        public byte U8()
        {
            Need(1);
            return _buf[_at++];
        }

        public ushort U16()
        {
            Need(2);
            var v = BinaryPrimitives.ReadUInt16BigEndian(_buf.AsSpan(_at, 2));
            _at += 2;
            return v;
        }

        public uint U32()
        {
            Need(4);
            var v = BinaryPrimitives.ReadUInt32BigEndian(_buf.AsSpan(_at, 4));
            _at += 4;
            return v;
        }

        public ulong U64()
        {
            Need(8);
            var v = BinaryPrimitives.ReadUInt64BigEndian(_buf.AsSpan(_at, 8));
            _at += 8;
            return v;
        }

        public string Str()
        {
            var n = U16();
            Need(n);
            string s;
            try
            {
                s = StrictUtf8.GetString(_buf, _at, n);
            }
            catch (ArgumentException)
            {
                throw new WireException(Code.Protocol, "string is not UTF-8");
            }
            _at += n;
            return s;
        }

        public byte[] Bytes()
        {
            var n = U32();
            if ((uint)(_finish - _at) < n)
            {
                throw new WireException(Code.Protocol, "frame ended early");
            }
            var b = new byte[(int)n];
            Buffer.BlockCopy(_buf, _at, b, 0, (int)n);
            _at += (int)n;
            return b;
        }

        public Id Id() => new(U64(), U64());

        public IReadOnlyList<T> List<T>(Func<T> item)
        {
            var n = U16();
            var list = new List<T>(n);
            for (var i = 0; i < n; i++)
            {
                list.Add(item());
            }
            return list;
        }

        public IReadOnlyList<Header> Headers() => List(() => new Header(Str(), Str()));
    }
}
