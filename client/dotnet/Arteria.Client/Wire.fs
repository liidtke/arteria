/// Frame codec for the Arteria wire protocol (docs/protocol.md). Mirrors `wire/` in Blood;
/// both are checked against testdata/frames.
module Arteria.Wire

open System
open System.Buffers.Binary
open System.IO
open System.Text

[<Literal>]
let Version = 1us

/// `features` bit for a link between two cluster nodes; clients never set it.
[<Literal>]
let FeaturePeer = 1UL

[<Literal>]
let HeaderLen = 9

[<Literal>]
let MaxPreauthFrame = 65536u

[<Literal>]
let private MaxShort = 65535

type Code =
  | Protocol = 1us
  | UnsupportedVersion = 2us
  | Unauthorized = 3us
  | Denied = 4us
  | UnknownTopic = 5us
  | UnknownSubscription = 6us
  | Conflict = 7us
  | Full = 8us
  | TooLarge = 9us
  | Invalid = 10us
  | UnknownTag = 11us
  | ShuttingDown = 12us
  | Internal = 13us
  | Busy = 14us

/// A failure to encode or decode, or a refusal from the broker.
exception WireError of code: Code * text: string

/// A message id: 16 bytes, `Hi` then `Lo` big-endian (a UUID in network byte order).
[<Struct>]
type Id =
  { Hi: uint64
    Lo: uint64 }

  static member OfGuid(g: Guid) =
    let b = g.ToByteArray(true)
    { Hi = BinaryPrimitives.ReadUInt64BigEndian(b.AsSpan(0, 8))
      Lo = BinaryPrimitives.ReadUInt64BigEndian(b.AsSpan(8, 8)) }

  member this.ToGuid() =
    let b = Array.zeroCreate<byte> 16
    BinaryPrimitives.WriteUInt64BigEndian(b.AsSpan(0, 8), this.Hi)
    BinaryPrimitives.WriteUInt64BigEndian(b.AsSpan(8, 8), this.Lo)
    Guid(b, true)

  static member New() = Id.OfGuid(Guid.CreateVersion7())

type Mode =
  | Shared = 0uy
  | Ordered = 1uy

type Backoff =
  | Exponential = 0uy
  | Fixed = 1uy

type Action =
  | Retry = 0uy
  | Dead = 1uy

/// A subscription's retry policy; 0 in any field means the broker default.
type Retry =
  { maxAttempts: uint16
    backoff: Backoff
    minMs: uint32
    maxMs: uint32
    leaseMs: uint32 }

  static member Default =
    { maxAttempts = 0us
      backoff = Backoff.Exponential
      minMs = 0u
      maxMs = 0u
      leaseMs = 0u }

type Header = { key: string; value: string }

/// One message in a PUBLISH. An empty key means no key.
type Message =
  { topic: string
    key: string
    id: Id
    headers: Header list
    body: byte[] }

/// The broker's answer for one published message: code is 0 when it was stored.
[<Struct>]
type Outcome =
  { code: uint16
    partition: uint16
    offset: uint64 }

type Delivery =
  { tag: uint64
    subscription: string
    topic: string
    partition: uint16
    offset: uint64
    attempt: uint16
    timestampMs: uint64
    id: Id
    key: string
    headers: Header list
    body: byte[] }

type Body =
  | Hello of version: uint16 * features: uint64 * name: string * token: string
  | Welcome of version: uint16 * features: uint64 * maxFrame: uint32 * maxInflight: uint32 * heartbeatMs: uint32
  | Ok
  | Error of code: Code * text: string
  | Ping
  | Pong
  | Close of code: uint16 * text: string
  | DeclareTopic of name: string * partitions: uint16 * maxBytes: uint64 * maxAgeMs: uint64 * minAgeMs: uint64
  | DeclareSubscription of name: string * topics: string list * mode: Mode * retry: Retry
  | Publish of Message list
  | Confirm of Outcome list
  | Subscribe of subscription: string * credit: uint32
  | Credit of subscription: string * credit: uint32
  | Deliver of Delivery
  | Ack of uint64 list
  | Nack of tag: uint64 * action: Action * delayMs: uint32 * reason: string
  | Extend of tag: uint64 * leaseMs: uint32
  | Unsubscribe of subscription: string
  // Peer links between cluster nodes only; clients never send or receive these.
  | PeerSubscribe of consumer: uint32 * subscription: string * credit: uint32
  | PeerCredit of consumer: uint32 * credit: uint32
  | PeerUnsubscribe of consumer: uint32
  | PeerDeliver of consumer: uint32 * delivery: Delivery
  | PeerBlocked of consumer: uint32

type Frame = { corr: uint32; body: Body }

let kind body =
  match body with
  | Hello _ -> 0x01uy
  | Welcome _ -> 0x02uy
  | Ok -> 0x03uy
  | Error _ -> 0x04uy
  | Ping -> 0x05uy
  | Pong -> 0x06uy
  | Close _ -> 0x07uy
  | DeclareTopic _ -> 0x10uy
  | DeclareSubscription _ -> 0x11uy
  | Publish _ -> 0x20uy
  | Confirm _ -> 0x21uy
  | Subscribe _ -> 0x30uy
  | Credit _ -> 0x31uy
  | Deliver _ -> 0x32uy
  | Ack _ -> 0x33uy
  | Nack _ -> 0x34uy
  | Extend _ -> 0x35uy
  | Unsubscribe _ -> 0x36uy
  | PeerSubscribe _ -> 0x40uy
  | PeerCredit _ -> 0x41uy
  | PeerUnsubscribe _ -> 0x42uy
  | PeerDeliver _ -> 0x43uy
  | PeerBlocked _ -> 0x44uy

// ---- encoding ----

type private Writer(out: MemoryStream) =
  let scratch = Array.zeroCreate<byte> 8

  member _.U8(v: byte) = out.WriteByte v

  member _.U16(v: uint16) =
    BinaryPrimitives.WriteUInt16BigEndian(scratch.AsSpan(), v)
    out.Write(scratch, 0, 2)

  member _.U32(v: uint32) =
    BinaryPrimitives.WriteUInt32BigEndian(scratch.AsSpan(), v)
    out.Write(scratch, 0, 4)

  member _.U64(v: uint64) =
    BinaryPrimitives.WriteUInt64BigEndian(scratch.AsSpan(), v)
    out.Write(scratch, 0, 8)

  member this.Str(s: string) =
    let b = Encoding.UTF8.GetBytes s
    if b.Length > MaxShort then raise (WireError(Code.Invalid, "string is too long"))
    this.U16(uint16 b.Length)
    out.Write(b, 0, b.Length)

  member this.Bytes(b: byte[]) =
    this.U32(uint32 b.Length)
    out.Write(b, 0, b.Length)

  member this.Count(n: int) =
    if n > MaxShort then raise (WireError(Code.Invalid, "list is too long"))
    this.U16(uint16 n)

  member this.Id(id: Id) =
    this.U64 id.Hi
    this.U64 id.Lo

  member this.Headers(hs: Header list) =
    this.Count(List.length hs)

    for h in hs do
      this.Str h.key
      this.Str h.value

let private writeDelivery (w: Writer) (d: Delivery) =
  w.U64 d.tag
  w.Str d.subscription
  w.Str d.topic
  w.U16 d.partition
  w.U64 d.offset
  w.U16 d.attempt
  w.U64 d.timestampMs
  w.Id d.id
  w.Str d.key
  w.Headers d.headers
  w.Bytes d.body

let private writeBody (w: Writer) body =
  match body with
  | Hello(version, features, name, token) ->
    w.U16 version
    w.U64 features
    w.Str name
    w.Str token
  | Welcome(version, features, maxFrame, maxInflight, heartbeatMs) ->
    w.U16 version
    w.U64 features
    w.U32 maxFrame
    w.U32 maxInflight
    w.U32 heartbeatMs
  | Ok
  | Ping
  | Pong -> ()
  | Error(code, text) ->
    w.U16(uint16 code)
    w.Str text
  | Close(code, text) ->
    w.U16 code
    w.Str text
  | DeclareTopic(name, partitions, maxBytes, maxAgeMs, minAgeMs) ->
    w.Str name
    w.U16 partitions
    w.U64 maxBytes
    w.U64 maxAgeMs
    w.U64 minAgeMs
  | DeclareSubscription(name, topics, mode, retry) ->
    w.Str name
    w.Count(List.length topics)
    topics |> List.iter w.Str
    w.U8(byte mode)
    w.U16 retry.maxAttempts
    w.U8(byte retry.backoff)
    w.U32 retry.minMs
    w.U32 retry.maxMs
    w.U32 retry.leaseMs
  | Publish messages ->
    w.Count(List.length messages)

    for m in messages do
      w.Str m.topic
      w.Str m.key
      w.Id m.id
      w.Headers m.headers
      w.Bytes m.body
  | Confirm outcomes ->
    w.Count(List.length outcomes)

    for o in outcomes do
      w.U16 o.code
      w.U16 o.partition
      w.U64 o.offset
  | Subscribe(subscription, credit)
  | Credit(subscription, credit) ->
    w.Str subscription
    w.U32 credit
  | Deliver d -> writeDelivery w d
  | Ack tags ->
    w.Count(List.length tags)
    tags |> List.iter w.U64
  | Nack(tag, action, delayMs, reason) ->
    w.U64 tag
    w.U8(byte action)
    w.U32 delayMs
    w.Str reason
  | Extend(tag, leaseMs) ->
    w.U64 tag
    w.U32 leaseMs
  | Unsubscribe subscription -> w.Str subscription
  | PeerSubscribe(consumer, subscription, credit) ->
    w.U32 consumer
    w.Str subscription
    w.U32 credit
  | PeerCredit(consumer, credit) ->
    w.U32 consumer
    w.U32 credit
  | PeerUnsubscribe consumer
  | PeerBlocked consumer -> w.U32 consumer
  | PeerDeliver(consumer, d) ->
    w.U32 consumer
    writeDelivery w d

/// The bytes of one frame, including its length field.
let encode (frame: Frame) : byte[] =
  use out = new MemoryStream()
  let w = Writer out
  w.U32 0u
  w.U8(kind frame.body)
  w.U32 frame.corr
  writeBody w frame.body
  let bytes = out.ToArray()
  BinaryPrimitives.WriteUInt32BigEndian(bytes.AsSpan(), uint32 (bytes.Length - 4))
  bytes

// ---- decoding ----

/// The length of the first frame in `buf[offset..offset+length)`, including its length field, or
/// None when it has not all arrived. Raises TooLarge past `maxFrame` as soon as the length is
/// known.
let frameLenAt (buf: byte[]) (offset: int) (length: int) (maxFrame: uint32) : int option =
  if length < 4 then
    None
  else
    let len = BinaryPrimitives.ReadUInt32BigEndian(ReadOnlySpan(buf, offset, 4))
    if len < 5u then raise (WireError(Code.Protocol, $"frame length {len} is below 5"))
    if len > maxFrame then raise (WireError(Code.TooLarge, $"frame length {len} is over {maxFrame}"))
    let total = int len + 4
    if length < total then None else Some total

/// The length of the first frame in `buf[0..count)`, including its length field, or None when it
/// has not all arrived. Raises TooLarge past `maxFrame` as soon as the length is known.
let frameLen (buf: byte[]) (count: int) (maxFrame: uint32) : int option =
  frameLenAt buf 0 count maxFrame

type private Reader(buf: byte[], start: int, finish: int) =
  let mutable at = start

  member _.IsDone = at = finish

  member _.Need(n: int) =
    if finish - at < n then raise (WireError(Code.Protocol, "frame ended early"))

  member this.U8() =
    this.Need 1
    let v = buf[at]
    at <- at + 1
    v

  member this.U16() =
    this.Need 2
    let v = BinaryPrimitives.ReadUInt16BigEndian(ReadOnlySpan(buf, at, 2))
    at <- at + 2
    v

  member this.U32() =
    this.Need 4
    let v = BinaryPrimitives.ReadUInt32BigEndian(ReadOnlySpan(buf, at, 4))
    at <- at + 4
    v

  member this.U64() =
    this.Need 8
    let v = BinaryPrimitives.ReadUInt64BigEndian(ReadOnlySpan(buf, at, 8))
    at <- at + 8
    v

  member this.Str() =
    let n = int (this.U16())
    this.Need n
    let s =
      try
        UTF8Encoding(false, true).GetString(buf, at, n)
      with :? ArgumentException ->
        raise (WireError(Code.Protocol, "string is not UTF-8"))
    at <- at + n
    s

  member this.Bytes() =
    let n = this.U32()
    if uint32 (finish - at) < n then raise (WireError(Code.Protocol, "frame ended early"))
    let b = buf[at .. at + int n - 1]
    at <- at + int n
    b

  member this.Id() =
    let hi = this.U64()
    let lo = this.U64()
    { Hi = hi; Lo = lo }

  member this.List(item: unit -> 'T) =
    let n = int (this.U16())
    List.init n (fun _ -> item ())

  member this.Headers() =
    this.List(fun () ->
      let key = this.Str()
      let value = this.Str()
      { key = key; value = value })

let private enumByte<'T when 'T: enum<byte>> (what: string) (v: byte) : 'T =
  if Enum.IsDefined(typeof<'T>, v) then
    LanguagePrimitives.EnumOfValue v
  else
    raise (WireError(Code.Protocol, $"unknown {what} {v}"))

let private readDelivery (r: Reader) =
  let tag = r.U64()
  let subscription = r.Str()
  let topic = r.Str()
  let partition = r.U16()
  let offset = r.U64()
  let attempt = r.U16()
  let timestamp = r.U64()
  let id = r.Id()
  let key = r.Str()
  let headers = r.Headers()
  let body = r.Bytes()

  { tag = tag
    subscription = subscription
    topic = topic
    partition = partition
    offset = offset
    attempt = attempt
    timestampMs = timestamp
    id = id
    key = key
    headers = headers
    body = body }

let private readBody (k: byte) (r: Reader) =
  match k with
  | 0x01uy ->
    let version = r.U16()
    let features = r.U64()
    let name = r.Str()
    let token = r.Str()
    Hello(version, features, name, token)
  | 0x02uy ->
    let version = r.U16()
    let features = r.U64()
    let maxFrame = r.U32()
    let maxInflight = r.U32()
    let heartbeat = r.U32()
    Welcome(version, features, maxFrame, maxInflight, heartbeat)
  | 0x03uy -> Ok
  | 0x04uy ->
    let code = r.U16()
    if not (Enum.IsDefined(typeof<Code>, code)) then raise (WireError(Code.Protocol, $"unknown error code {code}"))
    let text = r.Str()
    Error(LanguagePrimitives.EnumOfValue<uint16, Code> code, text)
  | 0x05uy -> Ping
  | 0x06uy -> Pong
  | 0x07uy ->
    let code = r.U16()
    let text = r.Str()
    Close(code, text)
  | 0x10uy ->
    let name = r.Str()
    let partitions = r.U16()
    let maxBytes = r.U64()
    let maxAge = r.U64()
    let minAge = r.U64()
    DeclareTopic(name, partitions, maxBytes, maxAge, minAge)
  | 0x11uy ->
    let name = r.Str()
    let topics = r.List(fun () -> r.Str())
    let mode = enumByte<Mode> "mode" (r.U8())
    let maxAttempts = r.U16()
    let backoff = enumByte<Backoff> "backoff" (r.U8())
    let minMs = r.U32()
    let maxMs = r.U32()
    let leaseMs = r.U32()

    DeclareSubscription(
      name,
      topics,
      mode,
      { maxAttempts = maxAttempts
        backoff = backoff
        minMs = minMs
        maxMs = maxMs
        leaseMs = leaseMs }
    )
  | 0x20uy ->
    Publish(
      r.List(fun () ->
        let topic = r.Str()
        let key = r.Str()
        let id = r.Id()
        let headers = r.Headers()
        let body = r.Bytes()
        { topic = topic
          key = key
          id = id
          headers = headers
          body = body })
    )
  | 0x21uy ->
    Confirm(
      r.List(fun () ->
        let code = r.U16()
        let partition = r.U16()
        let offset = r.U64()
        { code = code
          partition = partition
          offset = offset })
    )
  | 0x30uy ->
    let s = r.Str()
    Subscribe(s, r.U32())
  | 0x31uy ->
    let s = r.Str()
    Credit(s, r.U32())
  | 0x32uy -> Deliver(readDelivery r)
  | 0x33uy -> Ack(r.List(fun () -> r.U64()))
  | 0x34uy ->
    let tag = r.U64()
    let action = enumByte<Action> "action" (r.U8())
    let delay = r.U32()
    let reason = r.Str()
    Nack(tag, action, delay, reason)
  | 0x35uy ->
    let tag = r.U64()
    Extend(tag, r.U32())
  | 0x36uy -> Unsubscribe(r.Str())
  | 0x40uy ->
    let consumer = r.U32()
    let subscription = r.Str()
    PeerSubscribe(consumer, subscription, r.U32())
  | 0x41uy ->
    let consumer = r.U32()
    PeerCredit(consumer, r.U32())
  | 0x42uy -> PeerUnsubscribe(r.U32())
  | 0x43uy ->
    let consumer = r.U32()
    PeerDeliver(consumer, readDelivery r)
  | 0x44uy -> PeerBlocked(r.U32())
  | k -> raise (WireError(Code.Protocol, $"unknown frame kind {k}"))

/// Decodes one whole frame at `buf[offset..offset+length)`, as measured by frameLen.
let decodeAt (buf: byte[]) (offset: int) (length: int) : Frame =
  if length < HeaderLen then raise (WireError(Code.Protocol, "frame ended early"))
  let len = BinaryPrimitives.ReadUInt32BigEndian(ReadOnlySpan(buf, offset, 4))
  if int len + 4 <> length then raise (WireError(Code.Protocol, "frame length does not match its bytes"))
  let k = buf[offset + 4]
  let corr = BinaryPrimitives.ReadUInt32BigEndian(ReadOnlySpan(buf, offset + 5, 4))
  let r = Reader(buf, offset + HeaderLen, offset + length)
  let body = readBody k r
  if not r.IsDone then raise (WireError(Code.Protocol, $"frame kind {k} has trailing bytes"))
  { corr = corr; body = body }

let decode (bytes: byte[]) = decodeAt bytes 0 bytes.Length
