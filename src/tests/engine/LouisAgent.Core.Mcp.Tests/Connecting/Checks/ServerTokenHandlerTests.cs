using System.Security.Cryptography.X509Certificates;
using System.Text;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Mcp.Connecting;
using LouisAgent.Core.Mcp.Connecting.Checks;
using LouisAgent.Core.Mcp.Connecting.Clients;
using LouisAgent.Core.Mcp.Credentials;
using LouisAgent.Core.Mcp.Listing;
using LouisAgent.Core.Mcp.Messages;
using LouisAgent.Core.Mcp.Tests.Servers;
using LouisAgent.Core.Mcp.Tests.Servers.Acceptance;
using LouisAgent.Core.Mcp.Tests.Servers.Credentials;
using LouisAgent.Core.Mcp.Tests.Servers.Resources;
using LouisAgent.Core.Mcp.Tests.Tools.Endings;
using LouisAgent.Testing.Logging;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.AspNetCore;
using ModelContextProtocol.Protocol;

namespace LouisAgent.Core.Mcp.Tests.Connecting.Checks;

/// <summary>
/// Over real TLS to a pinned made-up server: every request to a server that carries a token carries the one the
/// product gave for that request, and a request with no token the product could give, or only plain http to go over,
/// is never sent, told as a call that didn't run, with no token in any word of it.
/// </summary>
public class ServerTokenHandlerTests
{
    /// <summary>The server's name in the settings.</summary>
    private const string Gate = "gate";

    /// <summary>The name of a second server.</summary>
    private const string Door = "door";

    /// <summary>The limits of every connection here.</summary>
    private static readonly McpServerLimits Limits = new();

    /// <summary>A call's arguments, when the tool takes none.</summary>
    private static readonly IReadOnlyDictionary<string, object?> NoArguments = new Dictionary<string, object?>();

    /// <summary>The certificate every secured made-up server here serves, pinned by every connection.</summary>
    private readonly X509Certificate2 _shown = MadeCertificate.OnANewKey();

    /// <summary>What a source gives instead of a token a request can carry.</summary>
    public enum NoUsableToken
    {
        /// <summary>It fails.</summary>
        Fails,

        /// <summary>It gives none.</summary>
        None,

        /// <summary>It gives a token with no text.</summary>
        Empty,

        /// <summary>It gives a token with a line break in it.</summary>
        LineBreak,

        /// <summary>It gives a token with a space in it.</summary>
        Space,

        /// <summary>It gives a token with a letter outside ASCII.</summary>
        OutsideAscii,
    }

    /// <summary>Lets go of the certificate once every test is done with it.</summary>
    [OneTimeTearDown]
    public void LetGoOfTheCertificate() => _shown.Dispose();

    /// <summary>
    /// Every kind of request carries a token, each the one the product gave when that request asked: the opening and
    /// its notice, a list, a call, a read, the notice of a stop and the goodbye.
    /// </summary>
    [Test]
    public async Task EveryRequest_CarriesTheTokenOfItsOwnAsk()
    {
        await using MadeUpServer server = await StartSecuredAsync(HttpServerSessionMode.Stateful);
        var tokens = new RecordingTokens();
        ServerConnection connection = ConnectTo(server, tokens);

        await connection.ListAsync(CancellationToken.None);
        await connection.CallAsync("look", NoArguments, CancellationToken.None);
        await connection.ReadAsync(MadeUpResources.Address, new AcceptsEveryList(), CancellationToken.None);
        await StopACallAsync(server, connection);
        await connection.DisposeAsync();

        IReadOnlyList<ServerRequest> heard = server.Requests;
        string[] kinds =
        [
            RequestMethods.Initialize, NotificationMethods.InitializedNotification, RequestMethods.ToolsList,
            RequestMethods.ToolsCall, RequestMethods.ResourcesRead, NotificationMethods.CancelledNotification,
            HttpMethod.Delete.Method,
        ];
        Assert.Multiple(() =>
        {
            Assert.That(heard.Select(request => request.Asks ?? request.Verb), Is.SupersetOf(kinds));
            Assert.That(heard.Select(request => request.Authorization),
                Is.EquivalentTo(Enumerable.Range(1, heard.Count).Select(ask => BearerOf(Gate, ask))));
            Assert.That(tokens.AsksFor(Gate), Is.EqualTo(heard.Count));
        });
    }

    /// <summary>
    /// Two servers asked for by one product each get the tokens it gave for them, and never the other's.
    /// </summary>
    [Test]
    public async Task EachServer_IsGivenItsOwnTokens()
    {
        await using MadeUpServer gate = await StartSecuredAsync();
        await using MadeUpServer door = await StartSecuredAsync();
        var tokens = new RecordingTokens();
        await using ServerConnection toGate = ConnectTo(gate, tokens);
        await using var toDoor = new ServerConnection(Door, door.Address, [CertificatePin.Of(_shown)], tokens, Limits,
            TimeProvider.System);

        await toGate.CallAsync("look", NoArguments, CancellationToken.None);
        await toDoor.CallAsync("look", NoArguments, CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(gate.Requests.Select(request => request.Authorization),
                Is.All.StartsWith($"Bearer {RecordingTokens.Seeded}-{Gate}-"));
            Assert.That(door.Requests.Select(request => request.Authorization),
                Is.All.StartsWith($"Bearer {RecordingTokens.Seeded}-{Door}-"));
            Assert.That(tokens.AsksFor(Gate), Is.EqualTo(gate.Requests.Count));
            Assert.That(tokens.AsksFor(Door), Is.EqualTo(door.Requests.Count));
        });
    }

    /// <summary>The watch hands the product's source only to a server its settings mark as carrying a token.</summary>
    [TestCase(true)]
    [TestCase(false)]
    public async Task TheSource_IsAskedOnlyForAServerMarkedToCarryAToken(bool carries)
    {
        await using MadeUpServer server = await StartSecuredAsync();
        McpServerOptions gate = server.Accept();
        gate.Pins = [CertificatePin.Of(_shown).Value];
        gate.CarriesToken = carries;
        var settings = new McpServersOptions { Servers = new Dictionary<string, McpServerOptions> { [Gate] = gate } };
        var tokens = new RecordingTokens();
        using var log = new KeptLog();
        await using var watch = new ServerWatch(settings, tokens, Limits, new TurnLimits(), new WaitingClock(),
            new Logger<ServerWatch>(log));

        await watch.StartingAsync(CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(watch.Slots[Gate].Reason, Is.Null, "the server was listed");
            Assert.That(tokens.AsksFor(Gate) > 0, Is.EqualTo(carries));
            Assert.That(server.Requests.Select(request => request.Authorization is not null), Is.All.EqualTo(carries));
        });
    }

    /// <summary>A request to another address is refused by the address check before the product is asked.</summary>
    [Test]
    public async Task ARequestToAnotherAddress_IsRefused_BeforeTheSourceIsAsked()
    {
        await using MadeUpServer server = await StartSecuredAsync();
        var tokens = new RecordingTokens();
        using HttpClient client = ServerHttpClient.Build(Gate, server.Address, [CertificatePin.Of(_shown)], tokens,
            Limits, TimeProvider.System);
        using var message = new StringContent("{}", Encoding.UTF8, "application/json");

        Exception? refused = await EndOfAsync(client.PostAsync(new Uri(server.Address, "/elsewhere"), message));

        Assert.Multiple(() =>
        {
            Assert.That(refused, Is.TypeOf<InvalidOperationException>());
            Assert.That(tokens.AsksFor(Gate), Is.Zero);
            Assert.That(server.Requests, Is.Empty);
        });
    }

    /// <summary>
    /// A source that fails, gives none or gives one no header can carry has nothing sent: the call didn't run, and its
    /// words say why.
    /// </summary>
    [TestCase(NoUsableToken.Fails, McpCredentialsErrorMessage.TokenSourceFailed)]
    [TestCase(NoUsableToken.None, McpCredentialsErrorMessage.TokenSourceGaveNone)]
    [TestCase(NoUsableToken.Empty, McpCredentialsErrorMessage.TokenUnfitForAHeader)]
    [TestCase(NoUsableToken.LineBreak, McpCredentialsErrorMessage.TokenUnfitForAHeader)]
    [TestCase(NoUsableToken.Space, McpCredentialsErrorMessage.TokenUnfitForAHeader)]
    [TestCase(NoUsableToken.OutsideAscii, McpCredentialsErrorMessage.TokenUnfitForAHeader)]
    public async Task ASourceWithNoUsableToken_SendsNothing_AndTheCallDidNotRun(NoUsableToken given,
        McpCredentialsErrorMessage reason)
    {
        await using MadeUpServer server = await StartSecuredAsync();
        var tokens = new RecordingTokens { Answers = AnswersOf(given) };
        await using ServerConnection connection = ConnectTo(server, tokens);

        CallsEnd end = await CallsEnd.OfAsync(connection);

        end.AssertNeverRan();
        AssertNotGiven(end, server, reason);
    }

    /// <summary>
    /// A source that never answers, and doesn't listen to its stop, holds a request no longer than a connection may
    /// take, whether the client is being opened or is open already, and the call didn't run.
    /// </summary>
    [TestCase(true)]
    [TestCase(false)]
    public async Task ASourceThatNeverAnswers_SendsNothing_WithinTheConnectLimit(bool whileOpening)
    {
        await using MadeUpServer server = await StartSecuredAsync();
        var tokens = new RecordingTokens();
        var clock = new WaitingClock();
        await using ServerConnection connection = ConnectTo(server, tokens, clock);
        if (!whileOpening) await connection.ListAsync(CancellationToken.None);

        // Each request the list sent began a wait of the connect limit for its token; they are told of first.
        int heardBefore = server.Requests.Count;
        for (int request = 0; request < heardBefore; request++) await clock.SeeAWaitOfAsync(Limits.ConnectTimeout);
        tokens.Answers = RecordingTokens.NeverAnswers;

        Task<CallsEnd> calling = CallsEnd.OfAsync(connection);
        await clock.SeeAWaitOfAsync(Limits.ConnectTimeout);
        clock.Advance(Limits.ConnectTimeout - TimeSpan.FromSeconds(1));
        bool endedEarly = calling.IsCompleted;
        clock.Advance(TimeSpan.FromSeconds(1));
        CallsEnd end = await calling;

        Assert.That(endedEarly, Is.False);
        end.AssertNeverRan();
        AssertNotGiven(end, server, McpCredentialsErrorMessage.TokenSourceTookTooLong, heardBefore);
    }

    /// <summary>
    /// A caller who stops the request while the source is asked ends it as a stop, and not as a token that wasn't
    /// given: nothing leaves, and the stop is the caller's own.
    /// </summary>
    [Test]
    public async Task ACallerWhoStops_WhileTheSourceIsAsked_EndsItAsAStop()
    {
        await using MadeUpServer server = await StartSecuredAsync();
        var tokens = new RecordingTokens();
        using HttpClient client = ServerHttpClient.Build(Gate, server.Address, [CertificatePin.Of(_shown)], tokens,
            Limits, TimeProvider.System);
        using var message = new StringContent("{}", Encoding.UTF8, "application/json");
        using var caller = new CancellationTokenSource();
        var asked = new TaskCompletionSource();
        tokens.Answers = async (_, _, stop) =>
        {
            asked.SetResult();
            await Task.Delay(Timeout.Infinite, stop);
            return null;
        };

        Task posting = client.PostAsync(server.Address, message, caller.Token);
        await asked.Task;
        await caller.CancelAsync();
        Exception? end = await EndOfAsync(posting);

        Assert.Multiple(() =>
        {
            Assert.That(end, Is.InstanceOf<OperationCanceledException>());
            Assert.That(server.Requests, Is.Empty);
        });
    }

    /// <summary>
    /// A server marked to carry a token but reached over plain http all the same is given none, and hears nothing; the
    /// product isn't asked for a token that couldn't go.
    /// </summary>
    [Test]
    public async Task AServerOnPlainHttp_IsGivenNoToken_AndHearsNothing()
    {
        await using MadeUpServer server = await MadeUpServer.StartAsync();
        var tokens = new RecordingTokens();
        await using ServerConnection connection = server.Connect(tokens: tokens);

        CallsEnd end = await CallsEnd.OfAsync(connection);

        end.AssertNeverRan();
        AssertNotGiven(end, server, McpCredentialsErrorMessage.TokenNotGivenOverPlainHttp);
        Assert.That(tokens.AsksFor(Gate), Is.Zero);
    }

    /// <summary>
    /// A failure under the SDK's client reaches the connection as it was thrown, whether the client was being opened
    /// or was open already.
    /// </summary>
    [TestCase(true)]
    [TestCase(false)]
    public async Task AFailureUnderTheClient_ReachesTheConnection_AsItWasThrown(bool whileOpening)
    {
        await using MadeUpServer server = await StartSecuredAsync();
        var tokens = new RecordingTokens();
        await using ServerConnection connection = ConnectTo(server, tokens);
        if (!whileOpening) await connection.ListAsync(CancellationToken.None);

        tokens.Answers = RecordingTokens.Fails;
        Exception? end = await EndOfAsync(connection.CallAsync("look", NoArguments, CancellationToken.None));

        Assert.That(end, Is.TypeOf<TokenNotGivenException>());
    }

    /// <summary>
    /// A request that carried its token to a server that is off fails as one that never left, and no word of it, the
    /// developer's log included, holds the token.
    /// </summary>
    [Test]
    public async Task ARequestWithItsToken_ToAServerThatIsOff_TellsNoToken()
    {
        await using MadeUpServer server = await StartSecuredAsync();
        var tokens = new RecordingTokens();
        await using ServerConnection connection = ConnectTo(server, tokens);
        await server.StopAsync();

        CallsEnd end = await CallsEnd.OfAsync(connection);

        end.AssertNeverRan();
        Assert.That(tokens.AsksFor(Gate), Is.Positive, "the request had its token");
        AssertNoTokenIn(end);
    }

    /// <summary>A made-up server over https, serving the certificate every connection here pins.</summary>
    private Task<MadeUpServer> StartSecuredAsync(HttpServerSessionMode sessions = HttpServerSessionMode.Stateless) =>
        MadeUpServer.StartAsync(sessions, _shown);

    /// <summary>A connection that pins the certificate and asks this source for its tokens.</summary>
    private ServerConnection ConnectTo(MadeUpServer server, RecordingTokens tokens, TimeProvider? clock = null) =>
        server.Connect(Limits, clock, [CertificatePin.Of(_shown)], tokens);

    /// <summary>The header a request carries with the token given at this ask for this server.</summary>
    private static string BearerOf(string server, int ask) => $"Bearer {RecordingTokens.TokenFor(server, ask)}";

    /// <summary>What a source answers with, for each way it gives no usable token.</summary>
    private static Func<string, int, CancellationToken, ValueTask<BearerToken?>> AnswersOf(NoUsableToken given) =>
        given switch
        {
            NoUsableToken.Fails => RecordingTokens.Fails,
            NoUsableToken.None => RecordingTokens.Gives(null),
            NoUsableToken.Empty => RecordingTokens.Gives(""),
            NoUsableToken.LineBreak => RecordingTokens.Gives($"{RecordingTokens.Seeded}\r\nX-Other: 1"),
            NoUsableToken.Space => RecordingTokens.Gives($"{RecordingTokens.Seeded} more"),
            NoUsableToken.OutsideAscii => RecordingTokens.Gives($"{RecordingTokens.Seeded}é"),
            _ => throw new ArgumentOutOfRangeException(nameof(given), given, null),
        };

    /// <summary>
    /// A call stopped by its caller while the server holds it, so the client tells the server of the stop, and the
    /// test waits until that notice has come.
    /// </summary>
    private static async Task StopACallAsync(MadeUpServer server, ServerConnection connection)
    {
        var calling = HeldRequests.Asking(RequestMethods.ToolsCall);
        server.StepsIn = calling.StepInAsync;
        using var caller = new CancellationTokenSource();

        Task<CallToolResult> call = connection.CallAsync("look", NoArguments, caller.Token);
        await calling.Came;
        var news = HeldRequests.Asking(NotificationMethods.CancelledNotification);
        server.StepsIn = news.StepInAsync;
        await caller.CancelAsync();
        await EndOfAsync(call);
        await news.Came;
        news.LetGo();
        server.StepsIn = null;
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

    /// <summary>
    /// The server heard nothing more than it had, and the call failed as a token not given, whose words name the
    /// server and this reason, and hold no token.
    /// </summary>
    private static void AssertNotGiven(CallsEnd end, MadeUpServer server, McpCredentialsErrorMessage reason,
        int heardBefore = 0)
    {
        Exception? why = end.Thrown?.InnerException;
        Assert.Multiple(() =>
        {
            Assert.That(server.Requests, Has.Count.EqualTo(heardBefore));
            Assert.That(why, Is.TypeOf<TokenNotGivenException>());
            Assert.That(why?.Message, Does.Contain(Gate).And.Contain(MessageText.Format(reason)));
        });
        AssertNoTokenIn(end);
    }

    /// <summary>
    /// No word of the call's end holds a token: not what the model read, not the developer's log at Debug, and not the
    /// failure with everything under it.
    /// </summary>
    private static void AssertNoTokenIn(CallsEnd end) =>
        Assert.That($"{end.Read}\n{end.ForADeveloper}\n{end.Thrown}", Does.Not.Contain(RecordingTokens.Seeded));
}
