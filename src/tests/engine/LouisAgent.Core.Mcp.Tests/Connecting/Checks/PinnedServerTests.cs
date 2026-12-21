using System.Net.Security;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Mcp.Connecting;
using LouisAgent.Core.Mcp.Connecting.Checks;
using LouisAgent.Core.Mcp.Connecting.Clients;
using LouisAgent.Core.Mcp.Credentials;
using LouisAgent.Core.Mcp.Listing;
using LouisAgent.Core.Mcp.Tests.Servers;
using LouisAgent.Core.Mcp.Tests.Servers.Acceptance;
using LouisAgent.Core.Mcp.Tests.Servers.Credentials;
using LouisAgent.Core.Mcp.Tests.Servers.Resources;
using LouisAgent.Core.Mcp.Tests.Tools.Endings;
using LouisAgent.Testing.Logging;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.Protocol;

namespace LouisAgent.Core.Mcp.Tests.Connecting.Checks;

/// <summary>
/// Over real TLS to a made-up server whose certificate nobody vouched for: a server is reached only while its key
/// matches a pin, on every new connection, and a key that doesn't is refused before any request leaves, told as a
/// call that didn't run, with the pin it showed ready to copy.
/// </summary>
public class PinnedServerTests
{
    /// <summary>The setting a person writes the server's pins in.</summary>
    private const string PinsKey = "McpServers:Servers:gate:Pins";

    /// <summary>A call's arguments, when the tool takes none.</summary>
    private static readonly IReadOnlyDictionary<string, object?> NoArguments = new Dictionary<string, object?>();

    /// <summary>A server whose key matches its pin is listed, called and read, though nobody vouched for it.</summary>
    [Test]
    public async Task AMatchingKey_IsListedCalledAndRead()
    {
        using X509Certificate2 shown = MadeCertificate.OnANewKey();
        await using MadeUpServer server = await MadeUpServer.StartAsync(certificate: shown);
        await using ServerConnection connection = server.Connect(pins: [CertificatePin.Of(shown)]);

        string listed = await ListedAsync(connection);
        string called = await CalledAsync(connection);
        string read = await OutcomeOfAsync(
            () => connection.ReadAsync(MadeUpResources.Address, new AcceptsEveryList(), CancellationToken.None),
            result => result.Contents.OfType<TextResourceContents>().Single().Text);

        Assert.Multiple(() =>
        {
            Assert.That(listed, Is.EqualTo("look"));
            Assert.That(called, Is.EqualTo("seen"));
            Assert.That(read, Is.EqualTo("seen"));
        });
    }

    /// <summary>
    /// A server that shows another key hears nothing, the call is told as not run, and the words for a developer give
    /// the pin it showed and the setting to write it in, and no address.
    /// </summary>
    [Test]
    public async Task AnotherKey_HearsNothing_AndTheCallDidNotRun()
    {
        using X509Certificate2 shown = MadeCertificate.OnANewKey();
        using X509Certificate2 pinned = MadeCertificate.OnANewKey();
        await using MadeUpServer server = await MadeUpServer.StartAsync(certificate: shown);
        await using ServerConnection connection = server.Connect(pins: [CertificatePin.Of(pinned)]);

        CallsEnd end = await CallsEnd.OfAsync(connection);

        end.AssertNeverRan();
        AssertRefusedWithThePinOf(shown, end, server);
    }

    /// <summary>The second of two pins lets the server in as the first does.</summary>
    [Test]
    public async Task ASecondPin_LetsTheServerInToo()
    {
        using X509Certificate2 shown = MadeCertificate.OnANewKey();
        using X509Certificate2 other = MadeCertificate.OnANewKey();
        await using MadeUpServer server = await MadeUpServer.StartAsync(certificate: shown);
        await using ServerConnection connection =
            server.Connect(pins: [CertificatePin.Of(other), CertificatePin.Of(shown)]);

        Assert.That(await ListedAsync(connection), Is.EqualTo("look"));
    }

    /// <summary>
    /// A server that renews its certificate on the same key, for another name and other days, still gets in.
    /// </summary>
    [Test]
    public async Task ACertificateIssuedAgain_OnTheSameKey_StillGetsIn()
    {
        using RSA key = MadeCertificate.NewKey();
        DateTimeOffset now = DateTimeOffset.UtcNow;
        using X509Certificate2 first = MadeCertificate.SignedWith(key, MadeCertificate.ThisMachine, now.AddDays(-1),
            now.AddDays(1));
        using X509Certificate2 renewed = MadeCertificate.SignedWith(key, "CN=gate.local", now.AddDays(-1),
            now.AddYears(1));
        await using MadeUpServer server = await MadeUpServer.StartAsync(certificate: first);
        await using ServerConnection connection = server.Connect(pins: [CertificatePin.Of(first)]);
        string listed = await ListedAsync(connection);

        await server.StopAsync();
        await server.StartAgainAsync(renewed);
        string called = await CalledAsync(connection);

        Assert.Multiple(() =>
        {
            Assert.That(listed, Is.EqualTo("look"));
            Assert.That(called, Is.EqualTo("seen"));
        });
    }

    /// <summary>
    /// With no pin, a certificate nobody vouched for is refused as it always was, and the developer's words give the
    /// pin it showed, so a person who trusts it can write it down.
    /// </summary>
    [Test]
    public async Task NoPin_ACertificateNobodyVouchedFor_IsRefusedWithThePinToCopy()
    {
        using X509Certificate2 shown = MadeCertificate.OnANewKey();
        await using MadeUpServer server = await MadeUpServer.StartAsync(certificate: shown);
        await using ServerConnection connection = server.Connect();

        CallsEnd end = await CallsEnd.OfAsync(connection);

        end.AssertNeverRan();
        AssertRefusedWithThePinOf(shown, end, server);
    }

    /// <summary>
    /// A server that turns to another key is refused on its next connection, though the first was trusted, and gets in
    /// again once its new pin is written.
    /// </summary>
    [Test]
    public async Task AServerThatTurnsToAnotherKey_IsRefusedUntilItsPinIsWritten()
    {
        using X509Certificate2 first = MadeCertificate.OnANewKey();
        using X509Certificate2 next = MadeCertificate.OnANewKey();
        await using MadeUpServer server = await MadeUpServer.StartAsync(certificate: first);
        await using ServerConnection connection = server.Connect(pins: [CertificatePin.Of(first)]);
        string trusted = await ListedAsync(connection);

        await server.StopAsync();
        await server.StartAgainAsync(next);
        CallsEnd refused = await CallsEnd.OfAsync(connection);
        await using ServerConnection written =
            server.Connect(pins: [CertificatePin.Of(first), CertificatePin.Of(next)]);
        string listed = await ListedAsync(written);

        Assert.Multiple(() =>
        {
            Assert.That(trusted, Is.EqualTo("look"));
            Assert.That(refused.Thrown?.InnerException, Is.TypeOf<CertificateNotApprovedException>());
            Assert.That(server.Calls, Is.Empty);
            Assert.That(listed, Is.EqualTo("look"));
        });
        refused.AssertNeverRan();
    }

    /// <summary>
    /// Every new connection shows its certificate to the check, on the same server and after it was started again, so
    /// a key is never trusted for having been trusted once.
    /// </summary>
    [Test]
    public async Task EveryNewConnection_ShowsItsCertificateToTheCheck()
    {
        using X509Certificate2 shown = MadeCertificate.OnANewKey();
        await using MadeUpServer server = await MadeUpServer.StartAsync(certificate: shown);
        server.StepsIn = (context, next) =>
        {
            context.Response.Headers.Connection = "close";
            return next(context);
        };
        var pinCheck = new CertificatePinCheck([CertificatePin.Of(shown)]);
        using SocketsHttpHandler sockets = ServerHttpClient.BuildSockets(new McpServerLimits(), pinCheck);
        int asked = 0;
        RemoteCertificateValidationCallback theChecks = sockets.SslOptions.RemoteCertificateValidationCallback!;
        sockets.SslOptions.RemoteCertificateValidationCallback = (sender, certificate, chain, errors) =>
        {
            Interlocked.Increment(ref asked);
            return theChecks(sender, certificate, chain, errors);
        };
        using var client = new HttpClient(sockets);

        // Three connections to the server as it runs, each closed by the server once it answered.
        List<string> answers = [];
        for (int time = 0; time < 3; time++) answers.Add(await AnsweredAsync(client, server.Address));

        int onTheSameRun = asked;
        await server.StopAsync();
        await server.StartAgainAsync();
        answers.Add(await AnsweredAsync(client, server.Address));

        Assert.Multiple(() =>
        {
            Assert.That(answers, Has.All.Match(@"^\d{3}$"), "each was answered");
            Assert.That(onTheSameRun, Is.EqualTo(3));
            Assert.That(asked, Is.EqualTo(4));
        });
    }

    /// <summary>
    /// A server with pins never resumes an earlier session, so every new connection shows its certificate; one
    /// without may.
    /// </summary>
    [Test]
    public void ResumingASession_IsOff_OnlyWhereThereArePins()
    {
        using X509Certificate2 shown = MadeCertificate.OnANewKey();
        var limits = new McpServerLimits();
        using SocketsHttpHandler pinned =
            ServerHttpClient.BuildSockets(limits, new CertificatePinCheck([CertificatePin.Of(shown)]));
        using SocketsHttpHandler unpinned = ServerHttpClient.BuildSockets(limits, new CertificatePinCheck([]));

        Assert.Multiple(() =>
        {
            Assert.That(pinned.SslOptions.AllowTlsResume, Is.False);
            Assert.That(unpinned.SslOptions.AllowTlsResume, Is.True);
        });
    }

    /// <summary>
    /// A key the check refused fails the handshake as .NET says a secure connection failed, and the address check tells
    /// it as a certificate not approved, before the message left.
    /// </summary>
    [Test]
    public async Task ARefusedKey_ReachesTheAddressCheck_AsASecureConnectionThatFailed()
    {
        using X509Certificate2 shown = MadeCertificate.OnANewKey();
        using X509Certificate2 pinned = MadeCertificate.OnANewKey();
        await using MadeUpServer server = await MadeUpServer.StartAsync(certificate: shown);
        using HttpClient client = ServerHttpClient.Build("gate", server.Address, [CertificatePin.Of(pinned)], null,
            new McpServerLimits(), TimeProvider.System);
        using var message = new StringContent("{}", Encoding.UTF8, "application/json");

        var refused = Assert.ThrowsAsync<CertificateNotApprovedException>(async () =>
            await client.PostAsync(server.Address, message));

        Assert.Multiple(() =>
        {
            Assert.That(refused.InnerException, Is.TypeOf<HttpRequestException>()
                .With.Property(nameof(HttpRequestException.HttpRequestError))
                .EqualTo(HttpRequestError.SecureConnectionError));
            Assert.That(server.Requests, Is.Empty);
        });
    }

    /// <summary>
    /// The watch hands each connection the pins its settings name, so a pinned server is listed at start.
    /// </summary>
    [Test]
    public async Task TheWatch_HandsEachConnectionThePinsOfItsSettings()
    {
        using X509Certificate2 shown = MadeCertificate.OnANewKey();
        await using MadeUpServer server = await MadeUpServer.StartAsync(certificate: shown);
        McpServerOptions gate = server.Accept();
        gate.Pins = [CertificatePin.Of(shown).Value];
        var settings = new McpServersOptions { Servers = new Dictionary<string, McpServerOptions> { ["gate"] = gate } };
        using var log = new KeptLog();
        await using var watch = new ServerWatch(settings, null, new McpServerLimits(), new TurnLimits(),
            new WaitingClock(), new Logger<ServerWatch>(log));

        await watch.StartingAsync(CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(watch.Slots["gate"].Reason, Is.Null);
            Assert.That(watch.Slots["gate"].Tools.Select(tool => tool.Name), Is.EqualTo(new[] { "gate_look" }));
        });
    }

    /// <summary>The names of the tools the server lists, or the kind of failure listing ended in.</summary>
    private static Task<string> ListedAsync(ServerConnection connection) =>
        OutcomeOfAsync(() => connection.ListAsync(CancellationToken.None),
            tools => string.Join(' ', tools.Select(tool => tool.Name)));

    /// <summary>What the server's tool said, or the kind of failure the call ended in.</summary>
    private static Task<string> CalledAsync(ServerConnection connection) =>
        OutcomeOfAsync(() => connection.CallAsync("look", NoArguments, CancellationToken.None),
            result => result.Content.OfType<TextContentBlock>().Single().Text);

    /// <summary>The status a request to the address was answered with, or the kind of failure it ended in.</summary>
    private static Task<string> AnsweredAsync(HttpClient client, Uri address) =>
        OutcomeOfAsync(() => client.GetAsync(address), reply =>
        {
            using (reply) return $"{(int)reply.StatusCode}";
        });

    /// <summary>
    /// What asking came to: what it said, or the kind of failure it ended in, so a test asserts either.
    /// </summary>
    private static async Task<string> OutcomeOfAsync<T>(Func<Task<T>> ask, Func<T, string> said)
    {
        try
        {
            return said(await ask());
        }
        catch (Exception failure)
        {
            return failure.GetType().Name;
        }
    }

    /// <summary>
    /// The server heard nothing, and the call failed as a certificate not approved, whose words give the pin of this
    /// certificate and the setting to write it in, and not the server's address.
    /// </summary>
    private static void AssertRefusedWithThePinOf(X509Certificate2 shown, CallsEnd end, MadeUpServer server)
    {
        Exception? why = end.Thrown?.InnerException;
        Assert.Multiple(() =>
        {
            Assert.That(server.Requests, Is.Empty);
            Assert.That(why, Is.TypeOf<CertificateNotApprovedException>());
            Assert.That(why?.Message, Does.Contain(CertificatePin.Of(shown).Value).And.Contain(PinsKey));
            Assert.That(why?.Message, Does.Not.Contain("127.0.0.1").And.Not.Contain($"{server.Address.Port}"));
        });
    }
}
