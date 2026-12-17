using LouisAgent.Abstractions.Packs;
using LouisAgent.Abstractions.Tools.Outcomes;
using LouisAgent.Core.Agent;
using LouisAgent.Core.Agent.Catalog;
using LouisAgent.Core.Agent.Toolsets;
using LouisAgent.Core.Mcp.Tests.Servers;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.Protocol;

namespace LouisAgent.Core.Mcp.Tests.Hosting;

/// <summary>
/// What a chat gets on a host whose program added its servers: the tools of those that answer, as they are when the
/// chat opens, and the same ones until it ends, though a call of them leaves only under the accepted list.
/// </summary>
public class ChatsOnServersTests
{
    private MadeUpServer _gate = null!;
    private MadeUpServer _barn = null!;

    /// <summary>Starts two servers.</summary>
    [SetUp]
    public async Task StartTheServers()
    {
        _gate = await MadeUpServer.StartAsync();
        _barn = await MadeUpServer.StartAsync();
    }

    /// <summary>Stops them.</summary>
    [TearDown]
    public async Task StopTheServers()
    {
        await _gate.DisposeAsync();
        await _barn.DisposeAsync();
    }

    /// <summary>A server that is up as the host starts is in the first chat, and in a console's one engine.</summary>
    [Test]
    public async Task AServerThatIsUpAtTheStart_IsInTheFirstChat()
    {
        await using ServersHost host = ComposeBoth();
        await host.Host.StartAsync();

        Assert.Multiple(() =>
        {
            Assert.That(ServersToolsOf(Open(host, "gate")), Is.EqualTo(new[] { "gate_look" }));
            Assert.That(ServersToolsOf(Open(host, "gate", "barn")), Is.EqualTo(new[] { "barn_look", "gate_look" }));
            Assert.That(ServersToolsOf(host.Context.Engine), Is.EqualTo(new[] { "barn_look", "gate_look" }));
        });
    }

    /// <summary>
    /// While one server is dark, a chat that can do without it opens without it and one that can't is told why, and
    /// the other server is there for both. The log names it once, and never its address.
    /// </summary>
    [Test]
    public async Task ADarkServer_IsSkippedOrRefused_AndLeavesTheOther()
    {
        _gate.StepsIn = MadeUpServer.TurnAway;
        await using ServersHost host = ComposeBoth();
        await host.Host.StartAsync();

        AgentEngine without = Open(host, "gate?", "barn");
        Assert.That(ServersToolsOf(without), Is.EqualTo(new[] { "barn_look" }));
        Assert.That(() => Ask(host, "gate", "barn"), Throws.TypeOf<ToolsetException>()
            .With.Message.Contains("gate").And.Message.Contains("hasn't answered since this host started"));
        Assert.That(host.Log.LinesFrom(LogLevel.Warning), Has.Count.EqualTo(1)
            .And.One.Contains("gate").And.None.Contains($"{_gate.Address.Port}"));
    }

    /// <summary>
    /// A server that answers late is in the next chat, under the very same list of toolsets, and a chat that was open
    /// already keeps the tools it has.
    /// </summary>
    [Test]
    public async Task ALateServer_JoinsTheNextChat_AndNoOpenOne()
    {
        _gate.StepsIn = MadeUpServer.TurnAway;
        await using ServersHost host = ComposeBoth();
        await host.Host.StartAsync();
        AgentEngine earlier = Open(host, "gate?", "barn?");
        await host.Clock.SeeAWaitOfAsync(ServersHost.Limits.AskAgainEvery);
        await host.Clock.SeeAWaitOfAsync(ServersHost.Limits.ListAgainEvery);

        _gate.StepsIn = null;
        host.Clock.Advance(ServersHost.Limits.AskAgainEvery);
        await host.Clock.SeeAWaitOfAsync(ServersHost.Limits.ListAgainEvery);

        Assert.Multiple(() =>
        {
            Assert.That(ServersToolsOf(Open(host, "gate?", "barn?")), Is.EqualTo(new[] { "barn_look", "gate_look" }));
            Assert.That(ServersToolsOf(earlier), Is.EqualTo(new[] { "barn_look" }));
        });
    }

    /// <summary>
    /// A server whose list changed is in no new chat, and an open one keeps its tools while no call of them leaves.
    /// Once it gives the accepted list again, the open chat's next call is answered and the next chat has it.
    /// </summary>
    [Test]
    public async Task AChangedList_TakesTheServerOffNewChats_AndStopsTheCallsOfAnOpenOne()
    {
        await using ServersHost host = ComposeBoth();
        await host.Host.StartAsync();
        await SeeBothAnsweredAsync(host);
        AgentEngine open = Open(host, "gate");
        AIFunction look = open.Tools.OfType<AIFunction>().Single(tool => tool.Name == "gate_look");
        Func<ListToolsRequestParams?, ListToolsResult> accepted = _gate.Lists;

        _gate.Lists = _ => new ListToolsResult
        {
            Tools =
            [
                new Tool
                {
                    Name = "look",
                    Description = "opens it"
                }
            ]
        };
        await ListBothAgainAsync(host);
        Assert.That(() => Ask(host, "gate"),
            Throws.TypeOf<ToolsetException>().With.Message.Contains("McpServers:Servers:gate:Hash"));
        int requestsBefore = _gate.Requests.Count;
        Assert.That(async () => await look.InvokeAsync(), Throws.TypeOf<EffectNotAppliedException>()
            .With.Message.Contains("no longer the ones a person accepted"));
        string[] toolsWhileRefused = ServersToolsOf(open);
        int requestsAfter = _gate.Requests.Count;

        _gate.Lists = accepted;
        await ListBothAgainAsync(host);
        object? seen = await look.InvokeAsync();

        Assert.Multiple(() =>
        {
            Assert.That(requestsAfter, Is.EqualTo(requestsBefore), "the server got no request for the refused call");
            Assert.That(toolsWhileRefused, Is.EqualTo(new[] { "gate_look" }));
            Assert.That($"{seen}", Does.Contain("seen"));
            Assert.That(_gate.Calls, Has.Count.EqualTo(1));
            Assert.That(Open(host, "gate"), Is.SameAs(open));
        });
    }

    /// <summary>
    /// A list refused after a chat was told its server is there, and before its tools are made, still gives that chat
    /// the reviewed tools, and leaves no broken engine behind for the next one.
    /// </summary>
    [Test]
    public async Task ARefusalWhileAChatOpens_LeavesItsToolsWhole()
    {
        Action whileOpening = () => { };
        var early = new PackMadeBefore(() => whileOpening());
        await using ServersHost host = ServersHost.Compose(Both(), agent => agent.AddPack(early));
        await host.Host.StartAsync();

        // The host's own engine is built first. In the chat after it, the other pack's tools are made after every
        // toolset was asked and before the server's are.
        _ = host.Context;
        whileOpening = () => host.Slots["gate"].Take(TestSlot.OtherList, version: null);
        AgentEngine opened = Open(host, "gate", PackMadeBefore.Toolset);

        Assert.That(host.Slots["gate"].Reason?.IsOff, Is.True, "it was refused while the chat opened");
        Assert.That(ServersToolsOf(opened), Is.EqualTo(new[] { "gate_look" }));
    }

    /// <summary>A host with no servers in its settings starts with no toolset more and not a word about it.</summary>
    [Test]
    public async Task WithNoServersNamed_TheHostStarts_AndSaysNothing()
    {
        await using ServersHost host = ServersHost.Compose([]);

        await host.Host.StartAsync();

        Assert.Multiple(() =>
        {
            Assert.That(host.Slots, Is.Empty);
            Assert.That(host.Host.Services.GetRequiredService<AgentCatalog>().Toolsets, Is.EqualTo(ToolsetCatalog.All));
            Assert.That(host.Log.LinesFrom(LogLevel.Warning), Is.Empty);
        });
    }

    /// <summary>The engine of a new chat that names these toolsets, which opens.</summary>
    private static AgentEngine Open(ServersHost host, params string[] toolsets)
    {
        AgentEngine? opened = null;
        Assert.That(() => opened = Ask(host, toolsets), Throws.Nothing);
        return opened!;
    }

    /// <summary>Asks for a new chat that names these toolsets, which may be refused.</summary>
    private static AgentEngine Ask(ServersHost host, params string[] toolsets) =>
        host.Context.Engines.GetOrCreate(toolsets);

    /// <summary>The servers' tools an engine has, in order of name.</summary>
    private static string[] ServersToolsOf(AgentEngine engine) =>
        [.. engine.Tools.Select(tool => tool.Name).Where(name => name.Contains('_')).Order(StringComparer.Ordinal)];

    /// <summary>Moves the clock until both servers are listed again, and waits until they were.</summary>
    private static async Task ListBothAgainAsync(ServersHost host)
    {
        host.Clock.Advance(ServersHost.Limits.ListAgainEvery);
        await SeeBothAnsweredAsync(host);
    }

    /// <summary>Waits until both servers have answered and are left alone for a while.</summary>
    private static async Task SeeBothAnsweredAsync(ServersHost host)
    {
        await host.Clock.SeeAWaitOfAsync(ServersHost.Limits.ListAgainEvery);
        await host.Clock.SeeAWaitOfAsync(ServersHost.Limits.ListAgainEvery);
    }

    /// <summary>The settings of both servers, each with the list it gives now accepted.</summary>
    private Dictionary<string, McpServerOptions> Both() => new()
    {
        ["barn"] = _barn.Accept(),
        ["gate"] = _gate.Accept(),
    };

    /// <summary>A host with both servers.</summary>
    private ServersHost ComposeBoth() => ServersHost.Compose(Both());

    /// <summary>A pack added before the servers, which does something of the test's as its tools are made.</summary>
    private sealed class PackMadeBefore(Action whileMade) : IAgentPack
    {
        /// <summary>Its one toolset.</summary>
        public const string Toolset = "early";

        /// <inheritdoc />
        public string Name => Toolset;

        /// <inheritdoc />
        public IReadOnlyList<PackToolset> Toolsets { get; } =
        [
            new(Toolset, "Made before the servers' tools", Skill: null, MissingSettings: _ => [], CreateTools: _ =>
            {
                whileMade();
                return [];
            }, ToolNames: []),
        ];

        /// <summary>None, from the provider the process knows already.</summary>
        public IFileProvider Prompts { get; } = new McpServersPack(new McpServersOptions()).Prompts;

        /// <inheritdoc />
        public IReadOnlyList<string> Requires => [];
    }
}
