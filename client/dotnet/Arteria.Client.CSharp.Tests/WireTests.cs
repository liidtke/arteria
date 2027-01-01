using System.Text;
using Arteria;
using Arteria.Wire;
using NUnit.Framework;

namespace Arteria.Client.CSharp.Tests;

public class WireTests
{
    private static readonly Id Id1 = new(0x0102030405060708UL, 0x090a0b0c0d0e0f10UL);
    private static readonly Header TypeHeader = new("type", "PaymentConfirmed");

    private static Frame[] Samples() =>
    [
        new(1, new Hello(WireConstants.Version, 0, "works-app", "secret")),
        new(1, new Welcome(WireConstants.Version, 0, 1_048_576, 256, 10_000)),
        new(2, new Ok()),
        new(3, new Error(Code.Conflict, "partitions differ")),
        new(4, new Ping()),
        new(4, new Pong()),
        new(0, new Close(0, "bye")),
        new(5, new DeclareTopic("PaymentConfirmed", 4, 0, 604_800_000, 86_400_000)),
        new(6, new DeclareSubscription("works-app", new[] { "PaymentConfirmed", "UserCreated" }, Mode.Ordered,
            new Retry(5, Backoff.Exponential, 1000, 300_000, 0))),
        new(7, new Publish(new[]
        {
            new Message("PaymentConfirmed", "org-2", Id1, new[] { TypeHeader }, Encoding.UTF8.GetBytes("""{"id":1}""")),
            new Message("UserCreated", "", new Id(0, 1), Array.Empty<Header>(), Array.Empty<byte>()),
        })),
        new(7, new Confirm(new[] { new Outcome(0, 1, 42), new Outcome((ushort)Code.Full, 0, 0) })),
        new(8, new Subscribe("works-app", 16)),
        new(0, new Credit("works-app", 32)),
        new(0, new Deliver(new Delivery(9, "works-app", "PaymentConfirmed", 1, 42, 2, 1_766_000_000_000,
            Id1, "org-2", new[] { TypeHeader }, Encoding.UTF8.GetBytes("{}")))),
        new(0, new Ack(new ulong[] { 9, 10, 11 })),
        new(10, new Nack(9, Arteria.Wire.Action.Dead, 0, "invalid document")),
        new(11, new Extend(9, 60_000)),
        new(12, new Unsubscribe("works-app")),
        new(13, new PeerSubscribe(3, "works-app", 0)),
        new(14, new PeerCredit(3, 8)),
        new(15, new PeerUnsubscribe(3)),
        new(0, new PeerDeliver(3, new Delivery(9, "works-app", "PaymentConfirmed", 1, 42, 1, 1_766_000_000_000,
            Id1, "", Array.Empty<Header>(), Encoding.UTF8.GetBytes("{}")))),
        new(0, new PeerBlocked(3)),
    ];

    private static readonly string[] Names =
    [
        "hello", "welcome", "ok", "error", "ping", "pong", "close", "declare_topic",
        "declare_subscription", "publish", "confirm", "subscribe", "credit", "deliver", "ack",
        "nack", "extend", "unsubscribe", "peer_subscribe", "peer_credit", "peer_unsubscribe",
        "peer_deliver", "peer_blocked",
    ];

    private static string GoldenDir()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var candidate = Path.Combine(dir.FullName, "testdata", "frames");
            if (Directory.Exists(candidate))
            {
                return candidate;
            }
            dir = dir.Parent;
        }
        throw new InvalidOperationException("testdata/frames not found");
    }

    [Test]
    public void Every_sample_matches_its_golden_file()
    {
        var samples = Samples();
        Assert.That(samples.Length, Is.EqualTo(Names.Length));
        for (var i = 0; i < samples.Length; i++)
        {
            var expected = File.ReadAllText(Path.Combine(GoldenDir(), $"{Names[i]}.hex")).Trim();
            Assert.That(Convert.ToHexStringLower(WireCodec.Encode(samples[i])), Is.EqualTo(expected), Names[i]);
            var decoded = WireCodec.Decode(Convert.FromHexString(expected));
            Assert.That(Convert.ToHexStringLower(WireCodec.Encode(decoded)), Is.EqualTo(expected), Names[i]);
        }
    }

    [Test]
    public void FrameLen_waits_for_whole_frame_and_malformed_frames_are_refused()
    {
        var two = WireCodec.Encode(new Frame(1, new Ping())).Concat(WireCodec.Encode(new Frame(2, new Pong()))).ToArray();
        Assert.That(WireCodec.FrameLen(two, 3, 1024), Is.Null);
        Assert.That(WireCodec.FrameLen(two, 8, 1024), Is.Null);
        Assert.That(WireCodec.FrameLen(two, two.Length, 1024), Is.EqualTo(9));
        Assert.That(WireCodec.DecodeAt(two, 9, 9), Is.EqualTo(new Frame(2, new Pong())));

        Code? Refusal(string hex)
        {
            try
            {
                var raw = Convert.FromHexString(hex);
                var n = WireCodec.FrameLen(raw, raw.Length, 1024);
                if (n is not null)
                {
                    _ = WireCodec.DecodeAt(raw, 0, n.Value);
                }
                return null;
            }
            catch (WireException e)
            {
                return e.Code;
            }
        }

        Assert.That(Refusal("000000040500000000"), Is.EqualTo(Code.Protocol));
        Assert.That(Refusal("00010000"), Is.EqualTo(Code.TooLarge));
        Assert.That(Refusal("00000005ff00000000"), Is.EqualTo(Code.Protocol));
        Assert.That(Refusal("000000060500000000aa"), Is.EqualTo(Code.Protocol));
        Assert.That(Refusal("00000008360000000000ff61"), Is.EqualTo(Code.Protocol));
        Assert.That(Refusal("0000000836000000000001ff"), Is.EqualTo(Code.Protocol));
        Assert.That(Refusal("00000009040000000000630000"), Is.EqualTo(Code.Protocol));
    }

    [Test]
    public void DeclareSubscription_equality_compares_topics_by_value()
    {
        var retry = new Retry(1, Backoff.Fixed, 10, 20, 30);
        var a = new DeclareSubscription("sub", new[] { "a", "b" }, Mode.Ordered, retry);
        var b = new DeclareSubscription("sub", new List<string> { "a", "b" }, Mode.Ordered, retry);
        Assert.That(a, Is.EqualTo(b));
        Assert.That(a.GetHashCode(), Is.EqualTo(b.GetHashCode()));
        Assert.That(a, Is.Not.EqualTo(new DeclareSubscription("sub", new[] { "b", "a" }, Mode.Ordered, retry)));
        Assert.That(a, Is.Not.EqualTo(new DeclareSubscription("sub", new[] { "a" }, Mode.Ordered, retry)));
        Assert.That(a, Is.Not.EqualTo(new DeclareSubscription("sub", new[] { "a", "b" }, Mode.Shared, retry)));
    }

    [Test]
    public void Ids_round_trip_through_guid_and_nodes_parse()
    {
        var g = Guid.Parse("01020304-0506-0708-090a-0b0c0d0e0f10");
        Assert.That(Id.OfGuid(g), Is.EqualTo(Id1));
        Assert.That(Id1.ToGuid(), Is.EqualTo(g));
        Assert.That(Nodes.Parse("10.0.0.1:5680"), Is.EqualTo(("10.0.0.1", 5680)));
        Assert.That(Nodes.Parse("broker.local:6000"), Is.EqualTo(("broker.local", 6000)));
        Assert.Throws<ArgumentException>(() => Nodes.Parse("nope"));
        Assert.Throws<ArgumentException>(() => Nodes.Parse("a:0"));
    }
}
