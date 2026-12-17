using LouisAgent.Core.Mcp.Connecting;
using LouisAgent.Core.Mcp.Tests.Servers;
using LouisAgent.Core.Mcp.Tests.Servers.Acceptance;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Time.Testing;
using ModelContextProtocol.AspNetCore;
using ModelContextProtocol.Protocol;

namespace LouisAgent.Core.Mcp.Tests.Connecting;

/// <summary>
/// A client whose server was lost is let go and the next need opens another, whoever still uses the old one finishes
/// first, and a connection ends cleanly whatever is still waiting on it.
/// </summary>
public class LostConnectionTests
{
    /// <summary>The limits of a test that moves its own clock.</summary>
    private static readonly McpServerLimits Limits = new();

    /// <summary>A server that went off and came back on its port is listed again over the same connection.</summary>
    [TestCase(HttpServerSessionMode.Stateless)]
    [TestCase(HttpServerSessionMode.Stateful)]
    public async Task AServerThatWasOff_AnswersAgain_OnceItIsBack(HttpServerSessionMode sessions)
    {
        await using MadeUpServer server = await MadeUpServer.StartAsync(sessions);
        await using ServerConnection connection = server.Connect();
        IReadOnlyList<Tool> before = await connection.ListAsync(CancellationToken.None);

        await server.StopAsync();
        Exception? whileOff = await EndOfAsync(connection.ListAsync(CancellationToken.None));
        await server.StartAgainAsync();
        Exception? after = await EndOfAsync(connection.ListAsync(CancellationToken.None));

        Assert.Multiple(() =>
        {
            Assert.That(before, Has.Count.EqualTo(1));
            Assert.That(whileOff, Is.Not.Null, "a server that is off gives no list");
            Assert.That(after, Is.Null, "the first ask after it is back is answered");
        });
    }

    /// <summary>A restart nobody saw costs a server without sessions nothing.</summary>
    [Test]
    public async Task ARestartNobodySaw_CostsNothing_WithoutSessions()
    {
        await using MadeUpServer server = await MadeUpServer.StartAsync();
        await using ServerConnection connection = server.Connect();
        await connection.ListAsync(CancellationToken.None);

        await server.StopAsync();
        server.Lists = _ => MadeUpServer.Page("look", "turn");
        await server.StartAgainAsync();
        IReadOnlyList<Tool> after = await connection.ListAsync(CancellationToken.None);

        Assert.That(after, Has.Count.EqualTo(2));
    }

    /// <summary>With sessions, one ask finds the old session gone, and the next opens a new one.</summary>
    [Test]
    public async Task ARestartNobodySaw_CostsOneAsk_WithSessions()
    {
        await using MadeUpServer server = await MadeUpServer.StartAsync(HttpServerSessionMode.Stateful);
        await using ServerConnection connection = server.Connect();
        await connection.ListAsync(CancellationToken.None);

        await server.StopAsync();
        await server.StartAgainAsync();
        Exception? first = await EndOfAsync(connection.ListAsync(CancellationToken.None));
        Exception? second = await EndOfAsync(connection.ListAsync(CancellationToken.None));

        Assert.Multiple(() =>
        {
            Assert.That(first, Is.Not.Null.And.Not.InstanceOf<OperationCanceledException>(),
                "the server no longer knows the session, and nobody stopped the ask");
            Assert.That(second, Is.Null);
            Assert.That(server.CountOf(RequestMethods.Initialize), Is.EqualTo(2));
        });
    }

    /// <summary>A client that couldn't list is none: its session is ended, and the next need opens another.</summary>
    [Test]
    public async Task AnOpeningThatFails_LeavesNothingHalfMade()
    {
        await using MadeUpServer server = await MadeUpServer.StartAsync(HttpServerSessionMode.Stateful);
        ServerConnection connection = server.Connect();
        server.StepsIn = RefuseLists;
        Exception? refused = await EndOfAsync(connection.ListAsync(CancellationToken.None));

        server.StepsIn = null;
        IReadOnlyList<Tool> tools = await connection.ListAsync(CancellationToken.None);
        await connection.DisposeAsync();

        Assert.Multiple(() =>
        {
            Assert.That(refused, Is.Not.Null);
            Assert.That(tools, Has.Count.EqualTo(1));
            Assert.That(server.CountOf(RequestMethods.Initialize), Is.EqualTo(2));
            Assert.That(server.CountOf(HttpMethod.Delete), Is.EqualTo(2), "each session was ended");
        });
    }

    /// <summary>One caller loses the server while another is being answered: the other gets its whole answer.</summary>
    [Test]
    public async Task ALostClient_IsEnded_OnlyAfterItsLastUser()
    {
        await using MadeUpServer server = await MadeUpServer.StartAsync(HttpServerSessionMode.Stateful);
        await using ServerConnection connection = server.Connect();
        await connection.ListAsync(CancellationToken.None);
        var listing = HeldRequests.Asking(RequestMethods.ToolsList);
        server.StepsIn = listing.StepInAsync;

        Task<IReadOnlyList<Tool>> slow = connection.ListAsync(CancellationToken.None);
        await listing.Came;
        server.StepsIn = RefuseLists;
        Exception? lost = await EndOfAsync(connection.ListAsync(CancellationToken.None));
        server.StepsIn = null;
        await connection.ListAsync(CancellationToken.None);
        listing.LetGo();
        Exception? slowEnd = await EndOfAsync(slow);

        Assert.Multiple(() =>
        {
            Assert.That(lost, Is.Not.Null);
            Assert.That(server.CountOf(RequestMethods.Initialize), Is.EqualTo(2), "the next need opened another");
            Assert.That(slowEnd, Is.Null, "the one still being answered was left alone");
        });
    }

    /// <summary>
    /// A session that ends while two use it fails both, and neither is told it was stopped, since nobody stopped it.
    /// </summary>
    [Test]
    public async Task ASessionThatEnds_IsNoStop_ForWhoeverStillUsesIt()
    {
        await using MadeUpServer server = await MadeUpServer.StartAsync(HttpServerSessionMode.Stateful);
        await using ServerConnection connection = server.Connect();
        await connection.ListAsync(CancellationToken.None);
        var listing = HeldRequests.Asking(RequestMethods.ToolsList);
        server.StepsIn = listing.StepInAsync;

        Task<IReadOnlyList<Tool>> still = connection.ListAsync(CancellationToken.None);
        await listing.Came;
        server.StepsIn = ForgetTheSession;
        Exception? told = await EndOfAsync(connection.ListAsync(CancellationToken.None));
        Exception? cutShort = await EndOfAsync(still);

        Assert.Multiple(() =>
        {
            Assert.That(told, Is.InstanceOf<HttpRequestException>());
            Assert.That(cutShort, Is.InstanceOf<IOException>().With.Message.Contains("gate"));
        });
    }

    /// <summary>Ending a connection tells the one who opens and the one who waits, and neither holds it up.</summary>
    [Test]
    public async Task EndingIt_EndsWhoeverWaits()
    {
        await using MadeUpServer server = await MadeUpServer.StartAsync();
        ServerConnection connection = server.Connect();
        var opening = HeldRequests.Asking(RequestMethods.ServerDiscover);
        server.StepsIn = opening.StepInAsync;

        Task<IReadOnlyList<Tool>> opener = connection.ListAsync(CancellationToken.None);
        await opening.Came;
        Task<IReadOnlyList<Tool>> waiter = connection.ListAsync(CancellationToken.None);
        Exception? ending = await EndOfAsync(connection.DisposeAsync().AsTask());
        Exception? endingAgain = await EndOfAsync(connection.DisposeAsync().AsTask());
        Exception?[] ends = [await EndOfAsync(opener), await EndOfAsync(waiter)];
        Exception? late = await EndOfAsync(connection.ListAsync(CancellationToken.None));

        Assert.Multiple(() =>
        {
            Assert.That(ending, Is.Null);
            Assert.That(endingAgain, Is.Null);
            Assert.That(ends, Is.All.InstanceOf<ObjectDisposedException>());
            Assert.That(late, Is.InstanceOf<ObjectDisposedException>(), "an ended connection opens nothing more");
            Assert.That(server.CountOf(RequestMethods.ServerDiscover), Is.EqualTo(1));
        });
    }

    /// <summary>A server that never answers the goodbye holds the end up no longer than connecting may take.</summary>
    [Test]
    public async Task AGoodbyeNobodyAnswers_IsLeft_AfterTheConnectLimit()
    {
        await using MadeUpServer server = await MadeUpServer.StartAsync(HttpServerSessionMode.Stateful);
        var clock = new FakeTimeProvider();
        ServerConnection connection = server.Connect(Limits, clock);
        await connection.ListAsync(CancellationToken.None);
        var goodbye = new HeldRequests(context => HttpMethods.IsDelete(context.Request.Method));
        server.StepsIn = goodbye.StepInAsync;

        Task ending = connection.DisposeAsync().AsTask();
        await goodbye.Came;
        bool endedBeforeTheLimit = ending.IsCompleted;
        clock.Advance(Limits.ConnectTimeout);

        Assert.Multiple(() =>
        {
            Assert.That(endedBeforeTheLimit, Is.False);
            Assert.That(async () => await ending.WaitAsync(HeldRequests.Patience), Throws.Nothing);
        });
    }

    /// <summary>A list that ran out of time is told so at once, not after its half-made client's goodbye.</summary>
    [Test]
    public async Task AnUnansweredGoodbye_NeverLengthensTheList()
    {
        await using MadeUpServer server = await MadeUpServer.StartAsync(HttpServerSessionMode.Stateful);
        var clock = new FakeTimeProvider();
        ServerConnection connection = server.Connect(Limits, clock);
        var ready = HeldRequests.Asking(NotificationMethods.InitializedNotification);
        var goodbye = new HeldRequests(context => HttpMethods.IsDelete(context.Request.Method));
        server.StepsIn = (context, next) => ready.StepInAsync(context, passed => goodbye.StepInAsync(passed, next));

        Task<IReadOnlyList<Tool>> list = connection.ListAsync(CancellationToken.None);
        await ready.Came;
        clock.Advance(Limits.ListTimeout);
        Exception? ended = await EndOfAsync(list);

        Assert.That(ended, Is.InstanceOf<TimeoutException>().With.Message.Contains("gate"));
        await goodbye.Came;
        goodbye.LetGo();
        await connection.DisposeAsync();
    }

    /// <summary>The server's answer to every list: an error of its own.</summary>
    private static Task RefuseLists(HttpContext context, RequestDelegate next) =>
        AnswerListsWith(StatusCodes.Status500InternalServerError, context, next);

    /// <summary>The server's answer to every list: it doesn't know the session.</summary>
    private static Task ForgetTheSession(HttpContext context, RequestDelegate next) =>
        AnswerListsWith(StatusCodes.Status404NotFound, context, next);

    /// <summary>Answers a list with this status, and lets everything else through.</summary>
    private static Task AnswerListsWith(int status, HttpContext context, RequestDelegate next)
    {
        if (MadeUpServer.AsksOf(context) != RequestMethods.ToolsList) return next(context);

        context.Response.StatusCode = status;
        return Task.CompletedTask;
    }

    /// <summary>What a task ended with: nothing when it went well, the test's own failure when it never did.</summary>
    private static async Task<Exception?> EndOfAsync(Task task)
    {
        try
        {
            await task.WaitAsync(HeldRequests.Patience);
            return null;
        }
        catch (Exception ended)
        {
            return task.IsCompleted ? ended : new AssertionException("it never ended", ended);
        }
    }
}
