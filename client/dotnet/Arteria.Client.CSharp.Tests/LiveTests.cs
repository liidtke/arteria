using System;
using System.Threading.Tasks;
using Arteria;
using NUnit.Framework;

namespace Arteria.Client.CSharp.Tests;

public class LiveTests
{
    private static string Env(string name) => Environment.GetEnvironmentVariable(name) ?? "";

    private static ConnectionOptions Options(string token)
    {
        var target = Environment.GetEnvironmentVariable("ARTERIA_TEST");
        if (string.IsNullOrEmpty(target))
        {
            Assert.Ignore("ARTERIA_TEST is not set");
        }
        var i = target.LastIndexOf(':');
        var caFile = Env("ARTERIA_TEST_TLS_CA");
        return new ConnectionOptions
        {
            Host = target[..i],
            Port = int.Parse(target[(i + 1)..]),
            Name = "csharp-live-test",
            Token = token,
            Tls = !string.IsNullOrEmpty(caFile),
            CaFile = caFile,
            ServerName = Env("ARTERIA_TEST_TLS_SERVER_NAME"),
        };
    }

    private static string Token()
    {
        var token = Environment.GetEnvironmentVariable("ARTERIA_TEST_TOKEN");
        return string.IsNullOrEmpty(token) ? "secret" : token;
    }

    [Test]
    public async Task Live_handshake_ping_and_close()
    {
        await using var connection = await Connection.ConnectAsync(Options(Token()));
        Assert.That(connection.Session.MaxFrame, Is.GreaterThan(65536u));
        await connection.PingAsync();
        await connection.PingAsync();
        await connection.CloseAsync();
    }
}
