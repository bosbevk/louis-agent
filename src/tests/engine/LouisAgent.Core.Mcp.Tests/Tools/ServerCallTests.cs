using LouisAgent.Core.Mcp.Connecting;
using LouisAgent.Core.Mcp.Tests.Servers;
using LouisAgent.Core.Mcp.Tests.Servers.Acceptance;
using Microsoft.Extensions.Time.Testing;
using ModelContextProtocol.AspNetCore;
using ModelContextProtocol.Protocol;

namespace LouisAgent.Core.Mcp.Tests.Tools;

/// <summary>
/// A call goes over the connection the list uses: one client for both, opened again after the server was lost, within
/// the call's own limit, and stopped at the server when its caller stops it.
/// </summary>
public class ServerCallTests
{
    /// <summary>The limits of a test that moves its own clock.</summary>
    private static readonly McpServerLimits Limits = new();

    /// <summary>A call that takes no arguments.</summary>
    private static readonly Dictionary<string, object?> Nothing = [];

    /// <summary>A list and the calls after it share one client.</summary>
    [Test]
    public async Task AListAndItsCalls_ShareOneClient()
    {
        await using MadeUpServer server = await MadeUpServer.StartAsync();
        await using ServerConnection connection = server.Connect();

        await connection.ListAsync(CancellationToken.None);
        await connection.CallAsync("look", Nothing, CancellationToken.None);
        await connection.CallAsync("look", Nothing, CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(server.Calls, Has.Count.EqualTo(2));
            Assert.That(server.CountOf(RequestMethods.ServerDiscover), Is.EqualTo(1));
            Assert.That(server.CountOf(RequestMethods.ToolsList), Is.EqualTo(1));
        });
    }

    /// <summary>A server that went off and came back answers the next call, over the same connection.</summary>
    [TestCase(HttpServerSessionMode.Stateless)]
    [TestCase(HttpServerSessionMode.Stateful)]
    public async Task AServerThatIsBack_AnswersTheNextCall(HttpServerSessionMode sessions)
    {
        await using MadeUpServer server = await MadeUpServer.StartAsync(sessions);
        await using ServerConnection connection = server.Connect();
        await connection.CallAsync("look", Nothing, CancellationToken.None);

        await server.StopAsync();
        Exception? whileOff = await EndOfAsync(connection.CallAsync("look", Nothing, CancellationToken.None));
        await server.StartAgainAsync();
        Exception? after = await EndOfAsync(connection.CallAsync("look", Nothing, CancellationToken.None));

        Assert.Multiple(() =>
        {
            Assert.That(whileOff, Is.Not.Null.And.Not.InstanceOf<OperationCanceledException>());
            Assert.That(after, Is.Null);
            Assert.That(server.Calls, Has.Count.EqualTo(2), "the one that failed was never sent again");
        });
    }

    /// <summary>
    /// A caller that stops is stopped, at once, the tool it called is too, and the client stays open for the next.
    /// </summary>
    [TestCase(HttpServerSessionMode.Stateless)]
    [TestCase(HttpServerSessionMode.Stateful)]
    public async Task ACallersStop_ReachesTheTool_AndStaysAStop(HttpServerSessionMode sessions)
    {
        await using MadeUpServer server = await MadeUpServer.StartAsync(sessions);
        await using ServerConnection connection = server.Connect();
        await connection.ListAsync(CancellationToken.None);
        int openings = OpeningsOf(server);
        var came = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var stopped = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        server.Answers = async (_, stop) =>
        {
            came.TrySetResult();
            // An endless wait ends only by the stop, so the stop is noted as the wait ends, never by a callback
            // that a wait ending on another thread could outrun.
            try
            {
                await Task.Delay(Timeout.InfiniteTimeSpan, stop);
            }
            finally
            {
                stopped.TrySetResult();
            }

            return MadeUpServer.Says("never");
        };
        using var caller = new CancellationTokenSource();

        Task<CallToolResult> call = connection.CallAsync("turn", Nothing, caller.Token);
        await came.Task.WaitAsync(HeldRequests.Patience);
        await caller.CancelAsync();
        Exception? told = await EndOfAsync(call);
        Exception? atTheTool = await EndOfAsync(stopped.Task);
        server.Answers = (_, _) => Task.FromResult(MadeUpServer.Says("seen"));
        await connection.CallAsync("look", Nothing, CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(told, Is.InstanceOf<OperationCanceledException>());
            Assert.That(atTheTool, Is.Null, "the tool was stopped too");
            Assert.That(OpeningsOf(server), Is.EqualTo(openings), "the server was never lost");
        });
    }

    /// <summary>
    /// A call that ran past its limit leaves no tool running at a server that keeps a session, also while another call
    /// keeps that session open.
    /// </summary>
    [Test]
    public async Task ACallPastItsLimit_StopsTheToolToo()
    {
        await using MadeUpServer server = await MadeUpServer.StartAsync(HttpServerSessionMode.Stateful);
        var clock = new FakeTimeProvider();
        await using ServerConnection connection = server.Connect(Limits, clock);
        var turnCame = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var lookCame = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var turnStopped = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        server.Answers = async (call, stop) =>
        {
            bool turns = call.Name == "turn";
            (turns ? turnCame : lookCame).TrySetResult();
            // An endless wait ends only by the stop, so the stop is noted as the wait ends.
            try
            {
                await Task.Delay(Timeout.InfiniteTimeSpan, stop);
            }
            finally
            {
                if (turns) turnStopped.TrySetResult();
            }

            return MadeUpServer.Says("never");
        };

        // The second call comes a second before the first one's limit, so it is still going when that runs out.
        Task<CallToolResult> turn = connection.CallAsync("turn", Nothing, CancellationToken.None);
        await turnCame.Task.WaitAsync(HeldRequests.Patience);
        clock.Advance(Limits.CallTimeout - TimeSpan.FromSeconds(1));
        Task<CallToolResult> look = connection.CallAsync("look", Nothing, CancellationToken.None);
        await lookCame.Task.WaitAsync(HeldRequests.Patience);
        clock.Advance(TimeSpan.FromSeconds(1));
        Exception? end = await EndOfAsync(turn);
        Exception? atTheTool = await EndOfAsync(turnStopped.Task);
        bool lookGoesOn = !look.IsCompleted;

        Assert.Multiple(() =>
        {
            Assert.That(end, Is.InstanceOf<TimeoutException>());
            Assert.That(atTheTool, Is.Null, "the tool was stopped too");
            Assert.That(lookGoesOn, Is.True, "the other call was left alone");
        });
    }

    /// <summary>A server that never takes the news of a stop holds up neither the caller nor the end.</summary>
    [Test]
    public async Task AStopTheServerNeverTakes_HoldsNobodyUp()
    {
        await using MadeUpServer server = await MadeUpServer.StartAsync(HttpServerSessionMode.Stateful);
        var clock = new FakeTimeProvider();
        ServerConnection connection = server.Connect(Limits, clock);
        await connection.ListAsync(CancellationToken.None);
        var calling = HeldRequests.Asking(RequestMethods.ToolsCall);
        server.StepsIn = calling.StepInAsync;
        using var caller = new CancellationTokenSource();

        Task<CallToolResult> call = connection.CallAsync("turn", Nothing, caller.Token);
        await calling.Came;
        var news = HeldRequests.Asking(NotificationMethods.CancelledNotification);
        server.StepsIn = news.StepInAsync;
        await caller.CancelAsync();
        Exception? told = await EndOfAsync(call);
        Exception? newsCame = await EndOfAsync(news.Came);
        Task ending = connection.DisposeAsync().AsTask();
        clock.Advance(Limits.ConnectTimeout);
        Exception? end = await EndOfAsync(ending);

        Assert.Multiple(() =>
        {
            Assert.That(told, Is.InstanceOf<OperationCanceledException>());
            Assert.That(newsCame, Is.Null, "the server was told");
            Assert.That(end, Is.Null, "the connection ended within the connect limit");
        });
    }

    /// <summary>
    /// The call's limit covers the opening of the connection as much as the tool's own work, and is no stop of the
    /// caller's.
    /// </summary>
    [TestCase(RequestMethods.ServerDiscover)]
    [TestCase(RequestMethods.ToolsCall)]
    public async Task ACallPastItsLimit_Fails(string asks)
    {
        await using MadeUpServer server = await MadeUpServer.StartAsync();
        var clock = new FakeTimeProvider();
        await using ServerConnection connection = server.Connect(Limits, clock);
        var held = HeldRequests.Asking(asks);
        server.StepsIn = held.StepInAsync;

        Task<CallToolResult> call = connection.CallAsync("turn", Nothing, CancellationToken.None);
        await held.Came;
        clock.Advance(Limits.CallTimeout - TimeSpan.FromSeconds(1));
        bool endedEarly = call.IsCompleted;
        clock.Advance(TimeSpan.FromSeconds(1));
        Exception? end = await EndOfAsync(call);

        Assert.Multiple(() =>
        {
            Assert.That(endedEarly, Is.False);
            Assert.That(end, Is.InstanceOf<TimeoutException>().With.Message.Contains("gate"));
        });
    }

    /// <summary>How many times a client was opened at the server, the older way or the newer.</summary>
    private static int OpeningsOf(MadeUpServer server) =>
        server.CountOf(RequestMethods.ServerDiscover) + server.CountOf(RequestMethods.Initialize);

    /// <summary>What a task ended with: nothing when it went well, the test's own failure when it never did.</summary>
    private static async Task<Exception?> EndOfAsync(Task task)
    {
        Task first = await Task.WhenAny(task, Task.Delay(HeldRequests.Patience));
        if (first != task) return new AssertionException("it never ended");

        try
        {
            await task;
            return null;
        }
        catch (Exception thrown)
        {
            return thrown;
        }
    }
}
