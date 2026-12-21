using System.Net;
using System.Security.Cryptography.X509Certificates;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Mcp.Connecting;
using LouisAgent.Core.Mcp.Connecting.Checks;
using LouisAgent.Core.Mcp.Credentials;
using LouisAgent.Core.Mcp.Listing;
using LouisAgent.Core.Mcp.Messages;
using LouisAgent.Core.Mcp.Messages.Holes.Connecting.Checks;
using LouisAgent.Core.Mcp.Tests.Servers;
using LouisAgent.Core.Mcp.Tests.Servers.Acceptance;
using LouisAgent.Core.Mcp.Tests.Servers.Credentials;
using LouisAgent.Core.Mcp.Tests.Tools.Endings;
using LouisAgent.Testing.Logging;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.AspNetCore;
using ModelContextProtocol.Protocol;

namespace LouisAgent.Core.Mcp.Tests.Connecting.Checks;

/// <summary>
/// A server that refuses a request's token with a 401 or a 403: the request is never sent again, the call is told
/// as one that didn't run, the product is told once for each refused request, and the words give the status and the
/// server's error code but never the token or an address.
/// </summary>
public class TokenRefusedTests
{
    /// <summary>The server's name in the settings.</summary>
    private const string Gate = "gate";

    /// <summary>The limits of every connection here.</summary>
    private static readonly McpServerLimits Limits = new();

    /// <summary>A call's arguments, when the tool takes none.</summary>
    private static readonly IReadOnlyDictionary<string, object?> NoArguments = new Dictionary<string, object?>();

    /// <summary>The certificate every made-up server here serves, pinned by every connection.</summary>
    private readonly X509Certificate2 _shown = MadeCertificate.OnANewKey();

    /// <summary>Lets go of the certificate once every test is done with it.</summary>
    [OneTimeTearDown]
    public void LetGoOfTheCertificate() => _shown.Dispose();

    /// <summary>
    /// With no token handler, the SDK hands a 401 up as .NET's own failure with its status, and sends nothing again,
    /// whether the client was being opened or was open.
    /// </summary>
    [TestCase(true)]
    [TestCase(false)]
    public async Task WithNoTokenHandler_TheSdkHandsUpA401_AsAStatusFailure(bool whileOpening)
    {
        await using MadeUpServer server = await MadeUpServer.StartAsync(certificate: _shown);
        await using ServerConnection connection = server.Connect(pins: [CertificatePin.Of(_shown)]);
        if (!whileOpening) await connection.ListAsync(CancellationToken.None);
        int heardBefore = server.Requests.Count;

        server.StepsIn = Refuses(StatusCodes.Status401Unauthorized, "invalid_token", _ => true);
        Exception? end = await EndOfAsync(connection.CallAsync("look", NoArguments, CancellationToken.None));

        string heard = string.Join(", ", server.Requests.Skip(heardBefore).Select(request => request.Asks));
        Assert.Multiple(() =>
        {
            Assert.That(end, Is.TypeOf<HttpRequestException>()
                .With.Property(nameof(HttpRequestException.StatusCode)).EqualTo(HttpStatusCode.Unauthorized), heard);
            Assert.That(server.Requests.Count - heardBefore, Is.EqualTo(1), heard);
        });
    }

    /// <summary>
    /// A call whose token is refused didn't run: it was posted once and never again, the tool never had it, the product
    /// was told once, and the words give the status and the error code, with no token and no address.
    /// </summary>
    [TestCase(StatusCodes.Status401Unauthorized, "invalid_token")]
    [TestCase(StatusCodes.Status403Forbidden, "insufficient_scope")]
    [TestCase(StatusCodes.Status401Unauthorized, null)]
    public async Task ACallWhoseTokenIsRefused_DidNotRun_AndWasPostedOnce(int status, string? error)
    {
        await using MadeUpServer server = await MadeUpServer.StartAsync(certificate: _shown);
        var tokens = new RecordingTokens();
        await using ServerConnection connection = ConnectTo(server, tokens);
        server.StepsIn = Refuses(status, error, Asking(RequestMethods.ToolsCall));

        CallsEnd end = await CallsEnd.OfAsync(connection);

        end.AssertNeverRan();
        string told = TextFor(status, error);
        Assert.Multiple(() =>
        {
            Assert.That(server.CountOf(RequestMethods.ToolsCall), Is.EqualTo(1), "posted once, never again");
            Assert.That(server.Calls, Is.Empty, "the tool never had it");
            Assert.That(tokens.RefusalsOf(Gate), Is.EqualTo(1));
            Assert.That(end.Thrown?.InnerException, Is.TypeOf<TokenRefusedException>().With.Message.EqualTo(told));
            Assert.That(end.ForADeveloper, Does.Contain(told));
        });
        AssertNothingSecretIn($"{end.Read}\n{end.ForADeveloper}\n{end.Thrown}", server);
    }

    /// <summary>A product that fails as it is told of a refusal changes nothing of how the call ended.</summary>
    [Test]
    public async Task AProductThatFailsToHearARefusal_ChangesNothingOfTheEnd()
    {
        await using MadeUpServer server = await MadeUpServer.StartAsync(certificate: _shown);
        var tokens = new RecordingTokens { FailsToHearRefusals = true };
        await using ServerConnection connection = ConnectTo(server, tokens);
        server.StepsIn = Refuses(StatusCodes.Status401Unauthorized, "invalid_token", Asking(RequestMethods.ToolsCall));

        CallsEnd end = await CallsEnd.OfAsync(connection);

        end.AssertNeverRan();
        Assert.That(end.Thrown?.InnerException, Is.TypeOf<TokenRefusedException>());
    }

    /// <summary>A refused goodbye tells the product once more, and the connection still ends quietly.</summary>
    [Test]
    public async Task ARefusedGoodbye_TellsTheProductOnceMore()
    {
        await using MadeUpServer server = await MadeUpServer.StartAsync(HttpServerSessionMode.Stateful, _shown);
        var tokens = new RecordingTokens();
        ServerConnection connection = ConnectTo(server, tokens);
        await connection.ListAsync(CancellationToken.None);
        server.StepsIn = Refuses(StatusCodes.Status401Unauthorized, "invalid_token",
            context => context.Request.Method == HttpMethods.Delete);

        Exception? end = await EndOfAsync(connection.DisposeAsync().AsTask());

        Assert.Multiple(() =>
        {
            Assert.That(end, Is.Null);
            Assert.That(server.CountOf(HttpMethod.Delete), Is.EqualTo(1));
            Assert.That(tokens.RefusalsOf(Gate), Is.EqualTo(1));
        });
    }

    /// <summary>After a refusal, the next call carries a fresh token and goes through.</summary>
    [Test]
    public async Task AfterARefusal_TheNextCallCarriesAFreshToken_AndGoesThrough()
    {
        await using MadeUpServer server = await MadeUpServer.StartAsync(certificate: _shown);
        var tokens = new RecordingTokens();
        await using ServerConnection connection = ConnectTo(server, tokens);
        int calls = 0;
        server.StepsIn = Refuses(StatusCodes.Status401Unauthorized, "invalid_token",
            context => MadeUpServer.AsksOf(context) == RequestMethods.ToolsCall &&
                       Interlocked.Increment(ref calls) == 1);

        CallsEnd refused = await CallsEnd.OfAsync(connection);
        Exception? next = await EndOfAsync(connection.CallAsync("look", NoArguments, CancellationToken.None));

        refused.AssertNeverRan();
        string?[] carried = [.. server.Requests.Where(IsACall).Select(request => request.Authorization)];
        Assert.Multiple(() =>
        {
            Assert.That(next, Is.Null);
            Assert.That(server.Calls, Has.Count.EqualTo(1));
            Assert.That(carried, Has.Length.EqualTo(2).And.Unique);
            Assert.That(tokens.RefusalsOf(Gate), Is.EqualTo(1));
        });
    }

    /// <summary>
    /// A server that refuses the token at listing is silent with one warning, its tools off, and nothing is thrown;
    /// no log line holds the token, and the warning holds no address.
    /// </summary>
    [Test]
    public async Task ARefusalAtListing_LeavesTheServerSilent_WithOneWarning()
    {
        await using MadeUpServer server = await MadeUpServer.StartAsync(certificate: _shown);
        McpServerOptions gate = server.Accept();
        gate.Pins = [CertificatePin.Of(_shown).Value];
        gate.CarriesToken = true;
        var settings = new McpServersOptions { Servers = new Dictionary<string, McpServerOptions> { [Gate] = gate } };
        var tokens = new RecordingTokens();
        using var log = new KeptLog();
        await using var watch = new ServerWatch(settings, tokens, Limits, new TurnLimits(), new WaitingClock(),
            new Logger<ServerWatch>(log));
        server.StepsIn = Refuses(StatusCodes.Status401Unauthorized, "invalid_token", _ => true);

        Exception? start = await EndOfAsync(watch.StartingAsync(CancellationToken.None));

        IReadOnlyList<string> warnings = log.LinesFrom(LogLevel.Warning);
        Assert.Multiple(() =>
        {
            Assert.That(start, Is.Null);
            Assert.That(watch.Slots[Gate].Reason?.IsOff, Is.True);
            Assert.That(warnings, Has.Count.EqualTo(1));
            Assert.That(tokens.RefusalsOf(Gate), Is.EqualTo(1));
            Assert.That(string.Join('\n', log.LinesFrom(LogLevel.Debug)), Does.Contain("401"));
        });
        AssertNothingSecretIn(string.Join('\n', warnings), server);
        Assert.That(string.Join('\n', log.LinesFrom(LogLevel.Trace)), Does.Not.Contain(RecordingTokens.Seeded));
    }

    /// <summary>
    /// The refusal's words give the error code of the Bearer challenge when RFC 6750 names it. Any other code is the
    /// server's own text, so it is told as none, and is never in the words, a seeded token or ten thousand characters
    /// among it.
    /// </summary>
    [TestCase("Bearer error=\"insufficient_scope\", scope=\"tools:call\"", "insufficient_scope")]
    [TestCase("Bearer error=invalid_token", "invalid_token")]
    [TestCase("Bearer realm=\"gate\"", null)]
    [TestCase($"Bearer error=\"{RecordingTokens.Seeded}\"", null)]
    public void TheWords_GiveTheKnownErrorCode_AndNothingOfAnyOther(string challenge, string? error)
    {
        using var reply = new HttpResponseMessage(HttpStatusCode.Unauthorized);
        reply.Headers.TryAddWithoutValidation("WWW-Authenticate", challenge);

        string words = TokenRefusedException.Of(Gate, reply).Message;

        Assert.Multiple(() =>
        {
            Assert.That(words, Is.EqualTo(TextFor(StatusCodes.Status401Unauthorized, error)));
            Assert.That(words, Does.Not.Contain(RecordingTokens.Seeded));
        });
    }

    /// <summary>A code of ten thousand characters is not in the words, and the words stay short.</summary>
    [Test]
    public void ACodeTenThousandCharactersLong_IsNotInTheWords()
    {
        using var reply = new HttpResponseMessage(HttpStatusCode.Forbidden);
        reply.Headers.TryAddWithoutValidation("WWW-Authenticate", $"Bearer error=\"{new string('a', 10_000)}\"");

        string words = TokenRefusedException.Of(Gate, reply).Message;

        Assert.That(words, Is.EqualTo(TextFor(StatusCodes.Status403Forbidden, null)).And.Length.LessThan(500));
    }

    /// <summary>A connection that pins the certificate and asks this source for its tokens.</summary>
    private ServerConnection ConnectTo(MadeUpServer server, RecordingTokens tokens) =>
        server.Connect(Limits, pins: [CertificatePin.Of(_shown)], tokens: tokens);

    /// <summary>Whether a request that reached the server was a call of a tool.</summary>
    private static bool IsACall(ServerRequest request) => request.Asks == RequestMethods.ToolsCall;

    /// <summary>The requests that ask for this over MCP.</summary>
    private static Func<HttpContext, bool> Asking(string asks) => context => MadeUpServer.AsksOf(context) == asks;

    /// <summary>
    /// Refuses the requests the test names with this status and a Bearer challenge, with this error code or none, as
    /// a server that checks its tokens first does.
    /// </summary>
    private static Func<HttpContext, RequestDelegate, Task> Refuses(int status, string? error,
        Func<HttpContext, bool> isRefused) =>
        (context, next) =>
        {
            if (!isRefused(context)) return next(context);

            context.Response.StatusCode = status;
            context.Response.Headers.WWWAuthenticate = error is null
                ? "Bearer realm=\"gate\""
                : $"Bearer realm=\"gate\", error=\"{error}\", error_description=\"refused, as it was sent\"";
            return Task.CompletedTask;
        };

    /// <summary>The words of a refusal with this status, and this error code or none.</summary>
    private static string TextFor(int status, string? error)
    {
        if (error is null)
        {
            var unexplained = new TokenRefusedWithoutErrorCodeHoles(Gate, status);
            return MessageText.Format(McpCredentialsErrorMessage.TokenRefusedWithoutErrorCode, unexplained);
        }

        var refused = new TokenRefusedHoles(Gate, status, error);
        return MessageText.Format(McpCredentialsErrorMessage.TokenRefused, refused);
    }

    /// <summary>How a task ended: what it threw, or nothing.</summary>
    private static async Task<Exception?> EndOfAsync(Task ending)
    {
        try
        {
            await ending;
            return null;
        }
        catch (Exception failure)
        {
            return failure;
        }
    }

    /// <summary>These words hold no token, and not the server's address or port.</summary>
    private static void AssertNothingSecretIn(string words, MadeUpServer server) =>
        Assert.That(words, Does.Not.Contain(RecordingTokens.Seeded).And.Not.Contain(server.Address.Authority));
}
