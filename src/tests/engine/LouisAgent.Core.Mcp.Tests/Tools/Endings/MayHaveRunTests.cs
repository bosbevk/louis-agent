using LouisAgent.Core.Mcp.Connecting;
using LouisAgent.Core.Mcp.Tests.Servers;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Time.Testing;
using ModelContextProtocol;
using ModelContextProtocol.Protocol;

namespace LouisAgent.Core.Mcp.Tests.Tools.Endings;

/// <summary>
/// A call that left and gave no result is told as one that may have run, whatever went wrong after it, and the server
/// counts one call. It is never told as one that didn't run, which would have the model make it again.
/// </summary>
public class MayHaveRunTests
{
    /// <summary>An answer that only marks its place, so the client comes back for the rest.</summary>
    private const string Marker = "id: 1\nretry: 10\ndata:\n\n";

    /// <summary>A request of the server's own, which the client answers with a message of its own.</summary>
    private const string Ping = "data: {\"jsonrpc\":\"2.0\",\"id\":9,\"method\":\"ping\"}\n\n";

    /// <summary>A server's wish for another round, in place of an answer.</summary>
    private const string WantsARound = """{"resultType":"input_required","requestState":"round 2"}""";

    /// <summary>A server's question to the person, in place of an answer.</summary>
    private const string AsksAPerson =
        """
        {"resultType":"input_required","requestState":"1","inputRequests":{"name":{"method":"elicitation/create",
         "params":{"message":"Who are you?","requestedSchema":{"type":"object","properties":{}}}}}}
        """;

    /// <summary>The limits of a test that moves its own clock, with a reply small enough to pass.</summary>
    private static readonly McpServerLimits Limits = new() { ReplyBytes = 8192 };

    private MadeUpServer _server = null!;
    private FakeTimeProvider _clock = null!;
    private ServerConnection _connection = null!;

    /// <summary>Starts a server, and the way to it on a clock that moves only when the test says so.</summary>
    [SetUp]
    public async Task StartAServer()
    {
        _server = await MadeUpServer.StartAsync();
        _clock = new FakeTimeProvider();
        _connection = _server.Connect(Limits, _clock);
    }

    /// <summary>Ends the way to it, then the server.</summary>
    [TearDown]
    public async Task StopTheServer()
    {
        await _connection.DisposeAsync();
        await _server.DisposeAsync();
    }

    /// <summary>A server that dies after its tool ran, with the answer still to send.</summary>
    [Test]
    public async Task AServerThatDiesAfterItsToolRan()
    {
        HttpContext? onTheWire = null;
        _server.StepsIn = OnACall((context, next) =>
        {
            onTheWire = context;
            return next(context);
        });
        _server.Answers = (_, _) =>
        {
            onTheWire!.Abort();
            return Task.FromResult(MadeUpServer.Says("turned"));
        };

        CallsEnd end = await CallsEnd.OfAsync(_connection);

        AssertOneCallThatMayHaveRun(end);
        Assert.That(_server.Calls, Has.Count.EqualTo(1), "the tool itself ran");
    }

    /// <summary>A tool that takes longer than a call may.</summary>
    [Test]
    public async Task AToolThatTakesTooLong()
    {
        var held = HeldRequests.Asking(RequestMethods.ToolsCall);
        _server.StepsIn = held.StepInAsync;

        Task<CallsEnd> call = CallsEnd.OfAsync(_connection);
        await held.Came;
        _clock.Advance(Limits.CallTimeout);

        AssertOneCallThatMayHaveRun(await call);
    }

    /// <summary>
    /// An answer that began, and whose server then went off, so whatever the client asks or answers next finds nobody:
    /// the rest of the answer, or a question of the server's own.
    /// </summary>
    [TestCase("data:", TestName = "AnAnswerThatBreaksOff_BeforeItsServerGoesOff")]
    [TestCase(Marker, TestName = "AMarker_BeforeItsServerGoesOff")]
    [TestCase(Ping, TestName = "AQuestion_BeforeItsServerGoesOff")]
    public async Task AnAnswerThatBegan(string began)
    {
        var written = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _server.StepsIn = OnACall(async (context, _) =>
        {
            context.Response.ContentType = "text/event-stream";
            await context.Response.WriteAsync(began);
            await context.Response.Body.FlushAsync();
            written.TrySetResult();
            await Task.Delay(Timeout.Infinite, context.RequestAborted);
        });

        Task<CallsEnd> call = CallsEnd.OfAsync(_connection);
        await written.Task.WaitAsync(HeldRequests.Patience);
        await _server.StopAsync();

        AssertOneCallThatMayHaveRun(await call);
    }

    /// <summary>An answer that ends with no more than its marker, and whose rest the server doesn't give.</summary>
    [Test]
    public async Task AnAnswerWhoseRestNeverComes()
    {
        _server.StepsIn = OnACall((context, _) =>
        {
            context.Response.ContentType = "text/event-stream";
            return context.Response.WriteAsync(Marker);
        });

        AssertOneCallThatMayHaveRun(await CallsEnd.OfAsync(_connection));
    }

    /// <summary>An answer larger than a reply may be.</summary>
    [Test]
    public async Task AnAnswerThatIsTooLarge()
    {
        _server.Answers = (_, _) => Task.FromResult(MadeUpServer.Says(new string('a', (int)Limits.ReplyBytes)));

        AssertOneCallThatMayHaveRun(await CallsEnd.OfAsync(_connection));
    }

    /// <summary>A server that wants another round, or a person's word, is a failure and never a wait.</summary>
    [TestCase(WantsARound, TestName = "AServerThatWantsAnotherRound")]
    [TestCase(AsksAPerson, TestName = "AServerThatAsksAPerson")]
    public async Task AServerThatWantsMore(string wants)
    {
        _server.StepsIn = OnACall((context, _) => MadeUpServer.WriteResultAsync(context, wants));

        AssertOneCallThatMayHaveRun(await CallsEnd.OfAsync(_connection));
    }

    /// <summary>A server that answers the call with a status of its own, after it read it.</summary>
    [TestCase(StatusCodes.Status401Unauthorized)]
    [TestCase(StatusCodes.Status404NotFound)]
    [TestCase(StatusCodes.Status503ServiceUnavailable)]
    public async Task AServerThatAnswersWithAStatus(int status)
    {
        _server.StepsIn = OnACall((context, _) =>
        {
            context.Response.StatusCode = status;
            return context.Response.WriteAsync("the motor at 10.1.2.3 is busy");
        });

        AssertOneCallThatMayHaveRun(await CallsEnd.OfAsync(_connection));
    }

    /// <summary>
    /// A server that answers the call with an error of its own. It sends the same code for a tool it doesn't have and
    /// for one that acted first, so the code never means that the tool didn't run.
    /// </summary>
    [Test]
    public async Task AServerThatAnswersWithAnError()
    {
        _server.Answers = (_, _) => throw new McpProtocolException("Unknown tool: 'turn' at 10.1.2.3",
            McpErrorCode.InvalidParams);

        CallsEnd end = await CallsEnd.OfAsync(_connection);

        AssertOneCallThatMayHaveRun(end);
        Assert.That(_server.Calls, Has.Count.EqualTo(1));
    }

    /// <summary>
    /// A server that was reached and then failed while the client was being opened. The call never left, but a server
    /// that was there is never told as one that wasn't.
    /// </summary>
    [TestCase(RequestMethods.ServerDiscover)]
    [TestCase(RequestMethods.ToolsList)]
    public async Task AServerThatFailsWhileItIsOpened(string asks)
    {
        _server.StepsIn = (context, next) =>
        {
            if (MadeUpServer.AsksOf(context) != asks) return next(context);

            context.Abort();
            return Task.CompletedTask;
        };

        (await CallsEnd.OfAsync(_connection)).AssertMayHaveRun();
    }

    /// <summary>
    /// The call's own limit that runs out while the connection is still being made, so before the connect limit: what
    /// ended it doesn't say that no connection was made, so neither does the model's text.
    /// </summary>
    [Test]
    public async Task TheCallsLimit_BeforeTheConnectLimit()
    {
        await using LoopbackListener hole = LoopbackListener.ThatSwallows();
        var patient = new McpServerLimits { ConnectTimeout = TimeSpan.FromHours(1) };
        await using var connection = new ServerConnection("gate", hole.Address, [], null, patient, _clock);

        Task<CallsEnd> call = CallsEnd.OfAsync(connection);
        await hole.Came;
        _clock.Advance(patient.CallTimeout);

        (await call).AssertMayHaveRun();
    }

    /// <summary>The call is told as one that may have run, and reached the server once.</summary>
    private void AssertOneCallThatMayHaveRun(CallsEnd end)
    {
        end.AssertMayHaveRun();
        Assert.Multiple(() =>
        {
            Assert.That(_server.CountOf(RequestMethods.ToolsCall), Is.EqualTo(1));
            Assert.That(end.ForADeveloper, Does.Contain("gate_turn").And.Contain("Exception"), "why, for a developer");
        });
    }

    /// <summary>Steps in on a call, and lets every other request through.</summary>
    private static Func<HttpContext, RequestDelegate, Task> OnACall(Func<HttpContext, RequestDelegate, Task> answer) =>
        (context, next) =>
            MadeUpServer.AsksOf(context) == RequestMethods.ToolsCall ? answer(context, next) : next(context);
}
