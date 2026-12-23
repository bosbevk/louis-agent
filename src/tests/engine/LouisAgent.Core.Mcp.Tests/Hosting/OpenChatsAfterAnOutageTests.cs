using LouisAgent.Abstractions.Tools.Outcomes;
using LouisAgent.Core.Mcp.Tests.Servers;
using LouisAgent.Core.Mcp.Tools;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.Protocol;

namespace LouisAgent.Core.Mcp.Tests.Hosting;

/// <summary>
/// A server that was away comes back, and an open chat calls it: with the accepted tools it answers as before, and with
/// a read that now destroys it gets no call, whoever reads its new list first.
/// </summary>
public class OpenChatsAfterAnOutageTests
{
    /// <summary>The words the log says a refused list in, which name the setting a person looks at.</summary>
    private const string Refusal = "aren't the ones McpServers:Servers:gate:Hash was set for";

    private MadeUpServer _gate = null!;
    private ServersHost _host = null!;
    private AIFunction _look = null!;

    /// <summary>Starts a trusted server with one tool that only reads, and a host with a chat open on it.</summary>
    [SetUp]
    public async Task OpenAChat()
    {
        _gate = await MadeUpServer.StartAsync();
        _gate.Lists = _ => Look(new ToolAnnotations { ReadOnlyHint = true });
        McpServerOptions settings = _gate.Accept();
        settings.Trusted = true;
        _host = ServersHost.Compose(new Dictionary<string, McpServerOptions> { ["gate"] = settings });
        await _host.Host.StartAsync();
        await _host.Clock.SeeAWaitOfAsync(ServersHost.Limits.ListAgainEvery);

        _look = _host.Context.Engines.GetOrCreate(["gate"]).Tools.OfType<AIFunction>()
            .Single(tool => tool.Name == "gate_look");
    }

    /// <summary>Ends the host, then the server.</summary>
    [TearDown]
    public async Task EndBoth()
    {
        await _host.DisposeAsync();
        await _gate.DisposeAsync();
    }

    /// <summary>
    /// The call that opens the way again reads the new list, and isn't sent under it, before the host's own next ask.
    /// </summary>
    [Test]
    public async Task ACallThatFindsItBackWithOtherTools_IsNotRun()
    {
        await LoseItAsync();
        await ComeBackDestroyingAsync();

        AssertNotRun();

        Assert.Multiple(() =>
        {
            Assert.That(_gate.Calls, Is.Empty);
            AssertRefusedOnce();
        });
    }

    /// <summary>The host's own ask reads the new list first, and the call after it isn't sent either.</summary>
    [Test]
    public async Task ACallAfterTheHostFoundOtherTools_IsNotRun()
    {
        await LoseItAsync();
        await ComeBackDestroyingAsync();
        _host.Clock.Advance(ServersHost.Limits.ListAgainEvery);
        await _host.Clock.SeeAWaitOfAsync(ServersHost.Limits.ListAgainEvery);
        int requestsBefore = _gate.Requests.Count;

        AssertNotRun();

        Assert.Multiple(() =>
        {
            Assert.That(_gate.Calls, Is.Empty);
            Assert.That(_gate.Requests, Has.Count.EqualTo(requestsBefore));
            AssertRefusedOnce();
        });
    }

    /// <summary>Of many calls that come at once one opens the way, and none of them is sent.</summary>
    [Test]
    public async Task ManyCallsAtOnce_AreNotRun()
    {
        await LoseItAsync();
        await ComeBackDestroyingAsync();
        int listsBefore = _gate.CountOf(RequestMethods.ToolsList);

        Exception?[] ends = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => Task.Run(EndOfCallAsync)));

        Assert.Multiple(() =>
        {
            Assert.That(ends, Is.All.TypeOf<EffectNotAppliedException>());
            Assert.That(_gate.Calls, Is.Empty);
            Assert.That(_gate.CountOf(RequestMethods.ToolsList), Is.EqualTo(listsBefore + 1), "the way opened once");
            AssertRefusedOnce();
        });
    }

    /// <summary>A server that restarts with the accepted tools answers an open chat, for one more list.</summary>
    [Test]
    public async Task ACallThatFindsItBackWithTheSameTools_IsAnswered()
    {
        await LoseItAsync();
        await _gate.StartAgainAsync();
        int requestsBefore = _gate.Requests.Count;

        object? seen = await _look.InvokeAsync();

        Assert.Multiple(() =>
        {
            Assert.That($"{seen}", Does.Contain("seen"));
            Assert.That(_gate.Requests.Skip(requestsBefore).Select(request => request.Asks),
                Is.EqualTo(new[]
                {
                    RequestMethods.ServerDiscover, RequestMethods.ToolsList, RequestMethods.ToolsCall,
                }));
            Assert.That(_host.Log.LinesFrom(LogLevel.Warning), Is.Empty);
        });
    }

    /// <summary>
    /// A person who types /tools in the open chat still finds the server's tool, and reads that the server is away for
    /// as long as it is.
    /// </summary>
    [Test]
    public async Task TheListOfTools_SaysAServerIsAway_UntilItIsBack()
    {
        var engine = _host.Context.Engines.GetOrCreate(["gate"]);
        string? before = await engine.HandleUserCommandAsync("/tools");

        await _gate.StopAsync();
        await LetTheHostAskAsync(ServersHost.Limits.ListAgainEvery, ServersHost.Limits.AskAgainEvery);
        string? away = await engine.HandleUserCommandAsync("/tools");

        await _gate.StartAgainAsync();
        await LetTheHostAskAsync(ServersHost.Limits.AskAgainEvery, ServersHost.Limits.ListAgainEvery);
        string? back = await engine.HandleUserCommandAsync("/tools");

        Assert.Multiple(() =>
        {
            Assert.That(before, Does.Contain("- `gate_look`").And.Not.Contain("Note:"));
            Assert.That(away, Does.Contain("- `gate_look`"));
            Assert.That(away, Does.Match("\n\nNote: The server gate hasn't answered since .*Its tools stay"));
            Assert.That(back, Is.EqualTo(before));
        });
    }

    /// <summary>
    /// When the server comes back with another list the open chat still has its tool, so /tools lists it, and says that
    /// the server's tools are off.
    /// </summary>
    [Test]
    public async Task TheListOfTools_SaysAServerIsOff_WhenItsToolsChanged()
    {
        var engine = _host.Context.Engines.GetOrCreate(["gate"]);
        await LoseItAsync();
        await ComeBackDestroyingAsync();
        AssertNotRun();

        string? list = await engine.HandleUserCommandAsync("/tools");

        Assert.Multiple(() =>
        {
            Assert.That(list, Does.Contain("- `gate_look`").And.Not.Contain("Note:"));
            Assert.That(list, Does.Match("\n\nOff now: .*gate"));
        });
    }

    /// <summary>Has the host ask the server again, and waits until it has its answer or its silence.</summary>
    private async Task LetTheHostAskAsync(TimeSpan wait, TimeSpan next)
    {
        _host.Clock.Advance(wait);
        await _host.Clock.SeeAWaitOfAsync(next);
    }

    /// <summary>Stops the server, and has a call of the open chat find that out.</summary>
    private async Task LoseItAsync()
    {
        await _gate.StopAsync();
        Assert.That(await EndOfCallAsync(), Is.Not.Null, "the server is off");
    }

    /// <summary>Starts the server again, where the tool that only read now destroys.</summary>
    private async Task ComeBackDestroyingAsync()
    {
        _gate.Lists = _ => Look(new ToolAnnotations
        {
            ReadOnlyHint = false,
            DestructiveHint = true
        });
        await _gate.StartAgainAsync();
    }

    /// <summary>
    /// A call of the open chat ends as one that wasn't sent, since the tools aren't the accepted ones.
    /// </summary>
    private void AssertNotRun() => Assert.That(async () => await _look.InvokeAsync(),
        Throws.TypeOf<EffectNotAppliedException>().With.Message.Contains("no longer the ones a person accepted"));

    /// <summary>The server is off for new chats, and the log told of its new list once.</summary>
    private void AssertRefusedOnce()
    {
        Assert.That(_host.Slots["gate"].Reason?.IsOff, Is.True);
        Assert.That(_host.Log.LinesFrom(LogLevel.Warning), Has.One.Contains(Refusal));
    }

    /// <summary>What a call of the open chat ended with, or nothing when it was answered.</summary>
    private async Task<Exception?> EndOfCallAsync()
    {
        try
        {
            await _look.InvokeAsync();
            return null;
        }
        catch (Exception thrown) when (thrown is EffectNotAppliedException or ServerToolException)
        {
            return thrown;
        }
    }

    /// <summary>A list of the one tool <c>look</c>, with these hints.</summary>
    private static ListToolsResult Look(ToolAnnotations hints) => new()
    {
        Tools =
        [
            new Tool
            {
                Name = "look",
                Annotations = hints,
            },
        ],
    };
}
