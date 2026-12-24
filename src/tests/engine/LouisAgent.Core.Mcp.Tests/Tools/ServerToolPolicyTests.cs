using System.Text.Json;
using LouisAgent.Abstractions.Packs.Files;
using LouisAgent.Abstractions.Sessions;
using LouisAgent.Core.Agent.Approvals;
using LouisAgent.Core.Agent.Tools;
using LouisAgent.Core.Audit.Records;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Mcp.Connecting;
using LouisAgent.Core.Mcp.Links;
using LouisAgent.Core.Mcp.Tests.Servers;
using LouisAgent.Core.Mcp.Tests.Servers.Acceptance;
using LouisAgent.Core.Mcp.Tools;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging.Abstractions;
using ModelContextProtocol.Protocol;

namespace LouisAgent.Core.Mcp.Tests.Tools;

/// <summary>
/// The host's policy says whether a server's tool runs: the default one runs a trusted read and asks about the rest,
/// and a host's own can tell one server's tool and one identity from another. What isn't run never reaches the server.
/// </summary>
public class ServerToolPolicyTests
{
    /// <summary>The hints of a tool that only reads.</summary>
    private static readonly ToolAnnotations Reads = new() { ReadOnlyHint = true };

    private MadeUpServer _server = null!;
    private ServerConnection _connection = null!;

    /// <summary>Starts a server, and the way to it.</summary>
    [SetUp]
    public async Task StartAServer()
    {
        _server = await MadeUpServer.StartAsync();
        _connection = _server.Connect();
    }

    /// <summary>Ends the way to it, then the server.</summary>
    [TearDown]
    public async Task StopTheServer()
    {
        await _connection.DisposeAsync();
        await _server.DisposeAsync();
    }

    /// <summary>A trusted read runs with nobody asked, and the audit says its effect was declared.</summary>
    [Test]
    public async Task ATrustedRead_RunsUnasked()
    {
        var agent = new AgentOnAServer(ToolOf("look", Reads, trusted: true));

        IReadOnlyList<AIContent> turn = await agent.CallAsync("gate_look");

        Assert.Multiple(() =>
        {
            Assert.That(turn.OfType<ToolApprovalRequestContent>(), Is.Empty);
            Assert.That(_server.Calls, Has.Count.EqualTo(1));
            Assert.That(agent.Audit.Records.Select(record => record.Effect.Source),
                Is.Not.Empty.And.All.EqualTo(EffectSource.Declared));
        });
    }

    /// <summary>Every other tool waits for a person, and the server hears nothing until then.</summary>
    [TestCase(true, null, false, TestName = "ATrustedToolThatDestroysNothing_IsAskedAbout")]
    [TestCase(true, true, true, TestName = "AToolThatReadsAndDestroys_IsAskedAbout")]
    [TestCase(false, true, false, TestName = "AnUntrustedRead_IsAskedAbout")]
    public async Task EveryOtherTool(bool trusted, bool? reads, bool? destroys)
    {
        var hints = new ToolAnnotations
        {
            ReadOnlyHint = reads,
            DestructiveHint = destroys
        };
        var agent = new AgentOnAServer(ToolOf("turn", hints, trusted));

        IReadOnlyList<AIContent> turn = await agent.CallAsync("gate_turn");

        Assert.Multiple(() =>
        {
            Assert.That(turn.OfType<ToolApprovalRequestContent>().Count(), Is.EqualTo(1));
            Assert.That(_server.Calls, Is.Empty);
        });
    }

    /// <summary>
    /// The default policy runs a trusted server's read tool with nobody asked, and asks about an untrusted one's; the
    /// server is asked for nothing either way, since the chat holds no link.
    /// </summary>
    [TestCase(true, 0)]
    [TestCase(false, 1)]
    public async Task ALinkReader_RunsUnasked_OnlyFromATrustedServer(bool trusted, int asked)
    {
        var limits = new McpServerLimits();
        var reader = new LinkReader("gate", new ServerLinkBook("gate", limits, TimeProvider.System), _connection,
            new AcceptsEveryList(), limits, trusted, NoSessionFiles.Instance, NullLogger.Instance);
        var agent = new AgentOnAServer(reader);

        IReadOnlyList<AIContent> turn = await agent.CallAsync("gate_read_link", """{"handle":"gate-1"}""");

        Assert.Multiple(() =>
        {
            Assert.That(turn.OfType<ToolApprovalRequestContent>().Count(), Is.EqualTo(asked));
            Assert.That(_server.CountOf(RequestMethods.ResourcesRead), Is.Zero);
        });
    }

    /// <summary>A visitor approves nothing, so what would be asked about is refused and never sent.</summary>
    [Test]
    public async Task InAVisitorsChat_WhatWouldBeAskedAbout_IsRefused()
    {
        var agent = new AgentOnAServer(ToolOf("turn", hints: null, trusted: true));
        var visitor = new TurnIdentity("guesthouse", IsDemonstration: false) { IsVisitor = true };

        IReadOnlyList<AIContent> turn = await agent.CallAsync("gate_turn", identity: visitor);

        Assert.Multiple(() =>
        {
            Assert.That(turn.OfType<ToolApprovalRequestContent>(), Is.Empty);
            Assert.That(ResultOf(turn).Result?.ToString(), Does.Contain("'gate_turn' was NOT run"));
            Assert.That(_server.Calls, Is.Empty);
        });
    }

    /// <summary>A tool that carries no effect is on the record with the worst case, assumed and not declared.</summary>
    [Test]
    public async Task AToolWithNoEffect_IsAssumedOnTheRecord()
    {
        var agent = new AgentOnAServer(ToolOf("turn", hints: null, trusted: true)) { Policy = new OnlyTheGatesTurn() };

        await agent.CallAsync("gate_turn", identity: new TurnIdentity("watchman", IsDemonstration: false));

        var worst = new AuditEffect(ReadOnly: false, Destructive: true, Idempotent: false, OpenWorld: true,
            EffectSource.Assumed);
        Assert.That(agent.Audit.Records.Select(record => record.Effect), Is.Not.Empty.And.All.EqualTo(worst));
    }

    /// <summary>A host's policy can run one server's one tool for one identity, and refuse all else.</summary>
    [TestCase("gate_turn", "watchman", 1)]
    [TestCase("gate_turn", "gardener", 0)]
    [TestCase("gate_look", "watchman", 0)]
    public async Task APolicy_AllowsOneServersTool_ForOneIdentity(string tool, string identity, int calls)
    {
        var agent = new AgentOnAServer(ToolOf("look", Reads, trusted: true), ToolOf("turn", hints: null, trusted: true))
        {
            Policy = new OnlyTheGatesTurn(),
        };

        await agent.CallAsync(tool, identity: new TurnIdentity(identity, IsDemonstration: false));

        Assert.That(_server.Calls, Has.Count.EqualTo(calls));
    }

    /// <summary>
    /// /tools puts a trusted server's tool under what the host's policy says of it, also when the server's own hints
    /// say the opposite.
    /// </summary>
    [TestCase(true, false, ToolApproval.Ask, "Needs your yes before it runs:",
        TestName = "AReadThePolicyAsksAbout_IsListedAsWaiting")]
    [TestCase(false, true, ToolApproval.Run, "Doesn't need your yes:",
        TestName = "ADestroyingToolThePolicyRuns_IsListedAsRunning")]
    public async Task TheListOfTools_FollowsThePolicy(bool reads, bool destroys, ToolApproval said, string heading)
    {
        var hints = new ToolAnnotations
        {
            ReadOnlyHint = reads,
            DestructiveHint = destroys
        };
        var agent = new AgentOnAServer(ToolOf("turn", hints, trusted: true)) { Policy = new SaysOfEach(said) };

        string? list = await agent.Build(new FakeChatClient()).HandleUserCommandAsync("/tools");

        string[] rows = (list ?? "").Split('\n');
        Assert.Multiple(() =>
        {
            Assert.That(rows, Has.One.EqualTo("- `gate_turn`"));
            Assert.That(rows.TakeWhile(row => row != "- `gate_turn`").LastOrDefault(row => !row.StartsWith("- ")),
                Is.EqualTo(heading));
        });
    }

    /// <summary>
    /// A call that leaves out what the tool needs is answered by core's guard, in the server's own words for it, and is
    /// never sent.
    /// </summary>
    [Test]
    public async Task ACallWithoutANeededArgument_IsNotSent()
    {
        const string needsAnAngle =
            """
            {"type":"object","required":["angle"],
             "properties":{"angle":{"type":"number","description":"How far, in degrees"}}}
            """;
        var agent = new AgentOnAServer(ToolOf("look", Reads, trusted: true, needsAnAngle));

        IReadOnlyList<AIContent> turn = await agent.CallAsync("gate_look", """{"speed":2}""");

        Assert.Multiple(() =>
        {
            Assert.That(ResultOf(turn).Result?.ToString(), Does.Contain("angle").And.Contain("How far, in degrees"));
            Assert.That(_server.Calls, Is.Empty);
        });
    }

    /// <summary>
    /// A needed argument whose schema says nothing but yes is more than the guard can describe: the call fails, and is
    /// not sent either.
    /// </summary>
    [Test]
    public async Task ACallTheGuardCantDescribe_FailsUnsent()
    {
        const string anythingGoes = """{"type":"object","properties":{"angle":true},"required":["angle"]}""";
        var agent = new AgentOnAServer(ToolOf("look", Reads, trusted: true, anythingGoes));

        IReadOnlyList<AIContent> turn = await agent.CallAsync("gate_look");

        Assert.Multiple(() =>
        {
            Assert.That(ResultOf(turn).Exception, Is.Not.Null);
            Assert.That(_server.Calls, Is.Empty);
        });
    }

    /// <summary>A tool of the server, as the agent has it.</summary>
    private ServerTool ToolOf(string name, ToolAnnotations? hints, bool trusted,
        string schema = """{"type":"object"}""")
    {
        var tool = new Tool
        {
            Name = name,
            Annotations = hints,
            InputSchema = JsonSerializer.Deserialize<JsonElement>(schema),
        };
        return new ServerTool("gate", tool, trusted, _connection, new AcceptsEveryList(), new TurnLimits(),
            NullLogger.Instance);
    }

    /// <summary>What the model read of its one call.</summary>
    private static FunctionResultContent ResultOf(IReadOnlyList<AIContent> turn) =>
        turn.OfType<FunctionResultContent>().Single();

    /// <summary>A host's own rule that says the same of every tool, whatever the tool does.</summary>
    private sealed class SaysOfEach(ToolApproval said) : IApprovalPolicy
    {
        /// <summary>Says it.</summary>
        public ToolApproval Decide(ToolEffect effect, string tool, TurnIdentity? identity) => said;
    }

    /// <summary>A host's own rule: the watchman may turn the gate's camera, and nothing else runs.</summary>
    private sealed class OnlyTheGatesTurn : IApprovalPolicy
    {
        /// <summary>Runs the one tool for the one identity, named as every server's tool is named.</summary>
        public ToolApproval Decide(ToolEffect effect, string tool, TurnIdentity? identity) =>
            tool == ServerToolName.Of("gate", "turn") && identity?.Name == "watchman"
                ? ToolApproval.Run
                : ToolApproval.Refuse;
    }
}
