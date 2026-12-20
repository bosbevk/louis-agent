using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Mcp.Listing;
using LouisAgent.Core.Mcp.Tests.Servers;
using LouisAgent.Testing.Logging;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.Protocol;

namespace LouisAgent.Core.Mcp.Tests.Listing;

/// <summary>
/// Every server is asked once as the host starts, and then for as long as the host runs: soon again while it is
/// silent, now and then while it answers, whatever becomes of the others.
/// </summary>
public class ServerWatchTests
{
    /// <summary>The name of the one server most tests have.</summary>
    private const string Gate = "gate";

    /// <summary>The name of a second one.</summary>
    private const string Barn = "barn";

    private static readonly McpServerLimits Limits = new();

    private WaitingClock _clock = null!;
    private KeptLog _log = null!;
    private MadeUpServer _gate = null!;

    /// <summary>Starts a server, and a clock and a log of the test's own.</summary>
    [SetUp]
    public async Task StartAServer()
    {
        _clock = new WaitingClock();
        _log = new KeptLog();
        _gate = await MadeUpServer.StartAsync();
    }

    /// <summary>Stops the server.</summary>
    [TearDown]
    public async Task StopTheServer()
    {
        await _gate.DisposeAsync();
        _log.Dispose();
    }

    /// <summary>A server that is up has its tools ready before the start goes on.</summary>
    [Test]
    public async Task AServerThatIsUp_IsListedBeforeTheStartGoesOn()
    {
        await using ServerWatch watch = WatchTheGate();

        await watch.StartingAsync(CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(watch.Slots[Gate].Reason, Is.Null);
            Assert.That(NamesOf(watch.Slots[Gate]), Is.EqualTo(new[] { "gate_look" }));
        });
    }

    /// <summary>However many servers are dark, the start waits for them together, the list limit once.</summary>
    [Test]
    public async Task DarkServers_HoldTheStartTogether_NoLongerThanTheListLimit()
    {
        await using MadeUpServer barn = await MadeUpServer.StartAsync();
        await using ServerWatch watch = Watch((Gate, _gate), (Barn, barn));
        HeldRequests atTheGate = Hold(_gate);
        HeldRequests atTheBarn = Hold(barn);

        Task starting = watch.StartingAsync(CancellationToken.None);
        Assert.That(starting.IsCompleted, Is.False, "it waits for them");
        await Task.WhenAll(atTheGate.Came, atTheBarn.Came);
        _clock.Advance(Limits.ListTimeout - TimeSpan.FromSeconds(1));
        bool isEarly = starting.IsCompleted;
        _clock.Advance(TimeSpan.FromSeconds(1));
        await starting.WaitAsync(HeldRequests.Patience);

        Assert.Multiple(() =>
        {
            Assert.That(isEarly, Is.False, "it gives them their time");
            Assert.That(watch.Slots[Gate].Reason?.Words, Does.Contain("hasn't answered"));
            Assert.That(watch.Slots[Barn].Reason?.Words, Does.Contain("hasn't answered"));
            Assert.That(_log.LinesFrom(LogLevel.Warning), Has.Count.EqualTo(2)
                .And.One.Contains(Gate).And.One.Contains(Barn));
        });
    }

    /// <summary>A silent server is asked again by itself, and has its tools once it answers.</summary>
    [Test]
    public async Task ASilentServer_IsAskedAgainSoon_UntilItAnswers()
    {
        _gate.StepsIn = MadeUpServer.TurnAway;
        await using ServerWatch watch = WatchTheGate();
        await StartAsync(watch);
        await _clock.SeeAWaitOfAsync(Limits.AskAgainEvery);

        _clock.Advance(Limits.AskAgainEvery);
        await _clock.SeeAWaitOfAsync(Limits.AskAgainEvery);
        bool isStillOff = watch.Slots[Gate].Reason is { IsOff: true };
        _gate.StepsIn = null;
        _clock.Advance(Limits.AskAgainEvery);
        await _clock.SeeAWaitOfAsync(Limits.ListAgainEvery);

        Assert.Multiple(() =>
        {
            Assert.That(isStillOff, Is.True);
            Assert.That(watch.Slots[Gate].Reason, Is.Null);
            Assert.That(NamesOf(watch.Slots[Gate]), Is.EqualTo(new[] { "gate_look" }));
            Assert.That(_log.LinesFrom(LogLevel.Warning), Has.Count.EqualTo(1), "its silence is told once");
            Assert.That(_log.LinesFrom(LogLevel.Information), Has.Count.EqualTo(2), "and its answer once");
        });
    }

    /// <summary>
    /// A server that answers is listed again now and then: a changed list takes its tools off, and the right one
    /// brings them back, at the same pace, since a refused server has answered too.
    /// </summary>
    [Test]
    public async Task AnAnsweringServer_IsListedAgainNowAndThen_RefusedOrNot()
    {
        await using ServerWatch watch = WatchTheGate();
        Func<ListToolsRequestParams?, ListToolsResult> accepted = _gate.Lists;
        await StartAsync(watch);
        await _clock.SeeAWaitOfAsync(Limits.ListAgainEvery);

        _gate.Lists = _ => Changed();
        _clock.Advance(Limits.ListAgainEvery);
        await _clock.SeeAWaitOfAsync(Limits.ListAgainEvery);
        string? refusal = watch.Slots[Gate].Reason?.Words;
        _gate.Lists = accepted;
        _clock.Advance(Limits.ListAgainEvery);
        await _clock.SeeAWaitOfAsync(Limits.ListAgainEvery);

        Assert.Multiple(() =>
        {
            Assert.That(refusal, Does.Contain("McpServers:Servers:gate:Hash"));
            Assert.That(watch.Slots[Gate].Reason, Is.Null);
        });
    }

    /// <summary>An accepted server that misses a list keeps its tools, and is asked again soon.</summary>
    [Test]
    public async Task AnAcceptedServerThatMissesAList_KeepsItsTools_AndIsAskedAgainSoon()
    {
        await using ServerWatch watch = WatchTheGate();
        await StartAsync(watch);
        await _clock.SeeAWaitOfAsync(Limits.ListAgainEvery);

        _gate.StepsIn = MadeUpServer.TurnAway;
        _clock.Advance(Limits.ListAgainEvery);
        await _clock.SeeAWaitOfAsync(Limits.AskAgainEvery);
        var silent = watch.Slots[Gate].Reason;
        string[] kept = NamesOf(watch.Slots[Gate]);
        _gate.StepsIn = null;
        _clock.Advance(Limits.AskAgainEvery);
        await _clock.SeeAWaitOfAsync(Limits.ListAgainEvery);

        Assert.Multiple(() =>
        {
            Assert.That(silent?.Words, Does.Contain("hasn't answered since"));
            Assert.That(silent?.IsOff, Is.False);
            Assert.That(kept, Is.EqualTo(new[] { "gate_look" }));
            Assert.That(watch.Slots[Gate].Reason, Is.Null);
        });
    }

    /// <summary>
    /// Whatever goes wrong with one server's list, round after round, that server is only silent: it is asked again,
    /// and the other one never hears of it.
    /// </summary>
    [TestCase(WrongAnswer.TurnedAway)]
    [TestCase(WrongAnswer.HungUp)]
    [TestCase(WrongAnswer.NotJson)]
    [TestCase(WrongAnswer.NoTools)]
    [TestCase(WrongAnswer.NoEnd)]
    public async Task WhateverGoesWrongWithAList_IsAMiss_AndEndsNothing(WrongAnswer answer)
    {
        await using MadeUpServer barn = await MadeUpServer.StartAsync();
        await using ServerWatch watch = Watch((Gate, _gate), (Barn, barn));
        Func<ListToolsRequestParams?, ListToolsResult> accepted = barn.Lists;
        Spoil(barn, answer);
        await StartAsync(watch);

        await _clock.SeeAWaitOfAsync(Limits.AskAgainEvery);
        _clock.Advance(Limits.AskAgainEvery);
        await _clock.SeeAWaitOfAsync(Limits.AskAgainEvery);
        bool isSilent = watch.Slots[Barn].Reason is { IsOff: true };
        barn.StepsIn = null;
        barn.Lists = accepted;
        _clock.Advance(Limits.AskAgainEvery);
        await _clock.SeeAWaitOfAsync(Limits.ListAgainEvery);
        await _clock.SeeAWaitOfAsync(Limits.ListAgainEvery);

        Assert.Multiple(() =>
        {
            Assert.That(isSilent, Is.True);
            Assert.That(watch.Slots[Barn].Reason, Is.Null);
            Assert.That(watch.Slots[Gate].Reason, Is.Null);
            Assert.That(_gate.CountOf(RequestMethods.ToolsList), Is.EqualTo(1));
        });
    }

    /// <summary>The host's stop during the start ends it at once, and no server is called silent for it.</summary>
    [Test]
    public async Task AStopDuringTheStart_IsHonouredAtOnce_AndIsNoSilence()
    {
        await using ServerWatch watch = WatchTheGate();
        HeldRequests held = Hold(_gate);
        using var stop = new CancellationTokenSource();

        Task starting = watch.StartingAsync(stop.Token);
        Assert.That(starting.IsCompleted, Is.False, "it waits for the server");
        await held.Came;
        await stop.CancelAsync();

        Assert.That(async () => await starting.WaitAsync(HeldRequests.Patience),
            Throws.InstanceOf<OperationCanceledException>());
        Assert.That(_log.LinesFrom(LogLevel.Trace), Is.Empty);
    }

    /// <summary>The host's stop ends the asking, also in the middle of a list, and is no silence.</summary>
    [Test]
    public async Task AStop_EndsTheAsking_AndIsNoSilence()
    {
        await using ServerWatch watch = WatchTheGate();
        HeldRequests held = await HoldTheSecondListAsync(watch);

        await held.Came;
        await watch.StopAsync(CancellationToken.None).WaitAsync(HeldRequests.Patience);

        Assert.Multiple(() =>
        {
            Assert.That(watch.ExecuteTask?.IsCompletedSuccessfully, Is.True);
            Assert.That(watch.Slots[Gate].Reason, Is.Null);
            Assert.That(_log.LinesFrom(LogLevel.Trace), Is.Empty);
        });
    }

    /// <summary>
    /// A host that ends without a stop ends the asking first, as work that is done, and the connections after it, so
    /// nothing is called a silence or a failure on the way out. After that nothing reaches a server any more.
    /// </summary>
    [Test]
    public async Task AnEndWithoutAStop_EndsTheAsking_AndThenTheConnections()
    {
        ServerWatch watch = WatchTheGate();
        HeldRequests held = await HoldTheSecondListAsync(watch);
        await held.Came;
        AIFunction look = watch.Slots[Gate].Tools.Single();

        await watch.DisposeAsync().AsTask().WaitAsync(HeldRequests.Patience);
        bool isAskingOver = watch.ExecuteTask!.IsCompletedSuccessfully;
        IReadOnlyList<string> saidOnTheWayOut = _log.LinesFrom(LogLevel.Trace);
        _gate.StepsIn = null;

        Assert.Multiple(() =>
        {
            Assert.That(isAskingOver, Is.True);
            Assert.That(saidOnTheWayOut, Is.Empty);
            Assert.That(async () => await look.InvokeAsync(), Throws.Exception);
            Assert.That(_gate.Calls, Is.Empty);
        });
    }

    /// <summary>With no server named there is nothing to ask, to wait for or to say.</summary>
    [Test]
    public async Task WithNoServerNamed_NothingIsAskedOrSaid()
    {
        await using ServerWatch watch = Watch();

        await StartAsync(watch);
        Task first = await Task.WhenAny(watch.ExecuteTask!, Task.Delay(HeldRequests.Patience));

        Assert.That(first, Is.SameAs(watch.ExecuteTask), "its work is over");
        Assert.That(_log.LinesFrom(LogLevel.Trace), Is.Empty);
    }

    /// <summary>The names of the tools a slot hands over.</summary>
    private static string[] NamesOf(ServerSlot slot) => [.. slot.Tools.Select(tool => tool.Name)];

    /// <summary>The list with the same tool in other words.</summary>
    private static ListToolsResult Changed() => new()
    {
        Tools =
        [
            new Tool
            {
                Name = "look",
                Description = "looks and tells"
            }
        ],
    };

    /// <summary>Starts the watch as a host does: the first try, then the rest.</summary>
    private static async Task StartAsync(ServerWatch watch)
    {
        await watch.StartingAsync(CancellationToken.None);
        await watch.StartAsync(CancellationToken.None);
    }

    /// <summary>Holds whatever is asked of this server.</summary>
    private static HeldRequests Hold(MadeUpServer server)
    {
        var held = new HeldRequests(_ => true);
        server.StepsIn = held.StepInAsync;
        return held;
    }

    /// <summary>Has a server give this wrong answer from now on.</summary>
    private static void Spoil(MadeUpServer server, WrongAnswer answer)
    {
        switch (answer)
        {
            case WrongAnswer.TurnedAway:
                server.StepsIn = MadeUpServer.TurnAway;
                break;
            case WrongAnswer.HungUp:
                server.StepsIn = (context, _) =>
                {
                    context.Abort();
                    return Task.CompletedTask;
                };
                break;
            case WrongAnswer.NotJson:
                server.StepsIn = (context, _) =>
                {
                    context.Response.ContentType = "application/json";
                    return context.Response.WriteAsync("<html>");
                };
                break;
            case WrongAnswer.NoTools:
                server.StepsIn = (context, next) => MadeUpServer.AsksOf(context) == RequestMethods.ToolsList
                    ? MadeUpServer.WriteResultAsync(context, """{"resultType":"complete","tools":null}""")
                    : next(context);
                break;
            case WrongAnswer.NoEnd:
                server.Lists = _ => MadeUpServer.Page(["look"], next: "more");
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(answer), answer, null);
        }
    }

    /// <summary>Starts the watch, and has its second list reach the server and wait there.</summary>
    private async Task<HeldRequests> HoldTheSecondListAsync(ServerWatch watch)
    {
        await StartAsync(watch);
        await _clock.SeeAWaitOfAsync(Limits.ListAgainEvery);
        HeldRequests held = Hold(_gate);
        _clock.Advance(Limits.ListAgainEvery);
        return held;
    }

    /// <summary>A watch over the one server.</summary>
    private ServerWatch WatchTheGate() => Watch((Gate, _gate));

    /// <summary>A watch over these servers, each with the list it gives now accepted.</summary>
    private ServerWatch Watch(params (string Name, MadeUpServer Server)[] servers)
    {
        var settings = new McpServersOptions
        {
            Servers = servers.ToDictionary(server => server.Name, server => server.Server.Accept()),
        };
        return new ServerWatch(settings, null, Limits, new TurnLimits(), _clock, new Logger<ServerWatch>(_log));
    }

    /// <summary>How a server can get its list wrong, each of which fails in another way.</summary>
    public enum WrongAnswer
    {
        /// <summary>It turns every request away.</summary>
        TurnedAway,

        /// <summary>It hangs up.</summary>
        HungUp,

        /// <summary>It answers with something that is no JSON.</summary>
        NotJson,

        /// <summary>It lists nothing where its tools belong.</summary>
        NoTools,

        /// <summary>Its list never ends.</summary>
        NoEnd,
    }
}
