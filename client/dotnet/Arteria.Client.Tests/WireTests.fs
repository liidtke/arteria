module Arteria.Client.Tests.WireTests

open System
open System.IO
open System.Text
open NUnit.Framework
open Arteria.Wire

let private id1 =
  { Hi = 0x0102030405060708UL
    Lo = 0x090a0b0c0d0e0f10UL }

let private typeHeader = { key = "type"; value = "PaymentConfirmed" }

/// The same frames as `samples()` in wire/frame_tests.blood, by golden file name.
let samples: (string * Frame) list =
  [ "hello", { corr = 1u; body = Hello(Version, 0UL, "works-app", "secret") }
    "welcome", { corr = 1u; body = Welcome(Version, 0UL, 1_048_576u, 256u, 10_000u) }
    "ok", { corr = 2u; body = Ok }
    "error", { corr = 3u; body = Error(Code.Conflict, "partitions differ") }
    "ping", { corr = 4u; body = Ping }
    "pong", { corr = 4u; body = Pong }
    "close", { corr = 0u; body = Close(0us, "bye") }
    "declare_topic", { corr = 5u; body = DeclareTopic("PaymentConfirmed", 4us, 0UL, 604_800_000UL, 86_400_000UL) }
    "declare_subscription",
    { corr = 6u
      body =
        DeclareSubscription(
          "works-app",
          [ "PaymentConfirmed"; "UserCreated" ],
          Mode.Ordered,
          { Retry.Default with
              maxAttempts = 5us
              minMs = 1000u
              maxMs = 300_000u }
        ) }
    "publish",
    { corr = 7u
      body =
        Publish
          [ { topic = "PaymentConfirmed"
              key = "org-2"
              id = id1
              headers = [ typeHeader ]
              body = Encoding.UTF8.GetBytes """{"id":1}""" }
            { topic = "UserCreated"
              key = ""
              id = { Hi = 0UL; Lo = 1UL }
              headers = []
              body = [||] } ] }
    "confirm",
    { corr = 7u
      body =
        Confirm
          [ { code = 0us; partition = 1us; offset = 42UL }
            { code = uint16 Code.Full
              partition = 0us
              offset = 0UL } ] }
    "subscribe", { corr = 8u; body = Subscribe("works-app", 16u) }
    "credit", { corr = 0u; body = Credit("works-app", 32u) }
    "deliver",
    { corr = 0u
      body =
        Deliver
          { tag = 9UL
            subscription = "works-app"
            topic = "PaymentConfirmed"
            partition = 1us
            offset = 42UL
            attempt = 2us
            timestampMs = 1_766_000_000_000UL
            id = id1
            key = "org-2"
            headers = [ typeHeader ]
            body = Encoding.UTF8.GetBytes "{}" } }
    "ack", { corr = 0u; body = Ack [ 9UL; 10UL; 11UL ] }
    "nack", { corr = 10u; body = Nack(9UL, Action.Dead, 0u, "invalid document") }
    "extend", { corr = 11u; body = Extend(9UL, 60_000u) }
    "unsubscribe", { corr = 12u; body = Unsubscribe "works-app" }
    "peer_subscribe", { corr = 13u; body = PeerSubscribe(3u, "works-app", 0u) }
    "peer_credit", { corr = 14u; body = PeerCredit(3u, 8u) }
    "peer_unsubscribe", { corr = 15u; body = PeerUnsubscribe 3u }
    "peer_deliver",
    { corr = 0u
      body =
        PeerDeliver(
          3u,
          { tag = 9UL
            subscription = "works-app"
            topic = "PaymentConfirmed"
            partition = 1us
            offset = 42UL
            attempt = 1us
            timestampMs = 1_766_000_000_000UL
            id = id1
            key = ""
            headers = []
            body = Encoding.UTF8.GetBytes "{}" }
        ) }
    "peer_blocked", { corr = 0u; body = PeerBlocked 3u } ]

let private goldenDir =
  let rec up (dir: DirectoryInfo) =
    let candidate = Path.Combine(dir.FullName, "testdata", "frames")

    if Directory.Exists candidate then candidate
    elif isNull dir.Parent then failwith "testdata/frames not found above the test directory"
    else up dir.Parent

  lazy (up (DirectoryInfo AppContext.BaseDirectory))

let private golden name =
  File.ReadAllText(Path.Combine(goldenDir.Value, $"{name}.hex")).Trim()

let private codeOf (f: unit -> obj) =
  try
    f () |> ignore
    None
  with WireError(code, _) ->
    Some code

[<Test>]
let ``every sample matches its golden file`` () =
  for name, frame in samples do
    let expected = golden name
    Assert.That(Convert.ToHexStringLower(encode frame), Is.EqualTo expected, name)
    Assert.That(decode (Convert.FromHexString expected), Is.EqualTo frame, name)

[<Test>]
let ``every golden file has a sample`` () =
  let files =
    Directory.GetFiles(goldenDir.Value, "*.hex")
    |> Array.map Path.GetFileNameWithoutExtension
    |> Set.ofArray

  Assert.That((files = (samples |> List.map fst |> Set.ofList)), Is.True)

[<Test>]
let ``frameLen waits for the whole frame and reads the first of two`` () =
  let two = Array.append (encode { corr = 1u; body = Ping }) (encode { corr = 2u; body = Pong })
  Assert.That(frameLen two 3 1024u, Is.EqualTo None)
  Assert.That(frameLen two 8 1024u, Is.EqualTo None)
  Assert.That(frameLen two two.Length 1024u, Is.EqualTo(Some 9))
  Assert.That(decodeAt two 9 9, Is.EqualTo { corr = 2u; body = Pong })

[<Test>]
let ``malformed frames are refused`` () =
  let refusal (hex: string) =
    let raw = Convert.FromHexString hex

    codeOf (fun () ->
      match frameLen raw raw.Length 1024u with
      | Some n -> box (decodeAt raw 0 n)
      | None -> null)

  Assert.That(refusal "000000040500000000", Is.EqualTo(Some Code.Protocol))
  Assert.That(refusal "00010000", Is.EqualTo(Some Code.TooLarge))
  Assert.That(refusal "00000005ff00000000", Is.EqualTo(Some Code.Protocol))
  Assert.That(refusal "000000060500000000aa", Is.EqualTo(Some Code.Protocol))
  Assert.That(refusal "00000008360000000000ff61", Is.EqualTo(Some Code.Protocol))
  Assert.That(refusal "0000000836000000000001ff", Is.EqualTo(Some Code.Protocol))
  Assert.That(refusal "00000009040000000000630000", Is.EqualTo(Some Code.Protocol))

[<Test>]
let ``ids round-trip through Guid in network byte order`` () =
  let g = Guid "01020304-0506-0708-090a-0b0c0d0e0f10"
  Assert.That(Id.OfGuid g, Is.EqualTo id1)
  Assert.That(id1.ToGuid(), Is.EqualTo g)

[<Test>]
let ``cluster nodes parse as host and port`` () =
  Assert.That(Arteria.Nodes.parse "10.0.0.1:5680", Is.EqualTo(("10.0.0.1", 5680)))
  Assert.That(Arteria.Nodes.parse "broker.local:6000", Is.EqualTo(("broker.local", 6000)))
  Assert.Throws<ArgumentException>(fun () -> Arteria.Nodes.parse "nope" |> ignore) |> ignore
  Assert.Throws<ArgumentException>(fun () -> Arteria.Nodes.parse "a:0" |> ignore) |> ignore

  let one =
    { Arteria.ClientOptions.Default with
        connection = { Arteria.ConnectionOptions.Default with host = "h"; port = 1 } }

  Assert.That((Arteria.Nodes.ofOptions one = [ "h", 1 ]), Is.True)
  Assert.That((Arteria.Nodes.ofOptions { one with nodes = [ "a:1"; "b:2" ] } = [ "a", 1; "b", 2 ]), Is.True)
