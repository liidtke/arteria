/// Run against a broker at ARTERIA_TEST (`127.0.0.1:5680`) with ARTERIA_TEST_TOKEN (default
/// `secret`); skipped when ARTERIA_TEST is not set.
module Arteria.Client.Tests.LiveTests

open System
open NUnit.Framework
open Arteria
open Arteria.Wire

let private options token =
  match Environment.GetEnvironmentVariable "ARTERIA_TEST" with
  | null
  | "" ->
    Assert.Ignore "ARTERIA_TEST is not set"
    ConnectionOptions.Default
  | target ->
    let i = target.LastIndexOf ':'

    { ConnectionOptions.Default with
        host = target[.. i - 1]
        port = int target[i + 1 ..]
        name = "dotnet-live-test"
        token = token }

let private token () =
  match Environment.GetEnvironmentVariable "ARTERIA_TEST_TOKEN" with
  | null
  | "" -> "secret"
  | t -> t

[<Test>]
let ``live: handshake, ping and close`` () =
  task {
    let! c = Connection.ConnectAsync(options (token ()))
    Assert.That(c.Session.maxFrame, Is.GreaterThan 65536u)
    do! c.PingAsync()
    do! c.PingAsync()
    do! c.CloseAsync()
  }

[<Test>]
let ``live: an unknown token is refused`` () =
  task {
    try
      let! c = Connection.ConnectAsync(options "not-the-token")
      do! c.CloseAsync()
      Assert.Fail "expected Unauthorized"
    with BrokerError(code, _) ->
      Assert.That(code, Is.EqualTo Code.Unauthorized)
  }
