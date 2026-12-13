using LouisAgent.Abstractions.Sessions;
using LouisAgent.Abstractions.Tools;
using LouisAgent.Core.Agent;
using LouisAgent.Core.Agent.Approvals;
using LouisAgent.Core.Audit.Records;
using LouisAgent.Core.Audit.Records.Attribution;
using LouisAgent.Core.Tests.Agent.Audit.Arguments;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Prompting.Providers;
using LouisAgent.Core.Usage.Records;
using Microsoft.Extensions.AI;

namespace LouisAgent.Core.Tests.Agent.Audit.Authority;

/// <summary>
/// A call's line says which agent ran it, for whom its host named, and what let it: the host's policy by its name, no
/// policy at all, or no gate, when the call came from outside any turn, as the MCP server's do.
/// </summary>
public class TurnAuthorityTests
{
    /// <summary>The engine's own name, which a turn with no identity runs as.</summary>
    private const string EngineName = "note-taker";

    /// <summary>A read the default policy lets run without asking.</summary>
    private sealed class NoteTools
    {
        /// <summary>Reads the note.</summary>
        [System.ComponentModel.Description("Reads the note")]
        [ToolEffect(ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false)]
        public string ReadNote() => "the note";
    }

    private RecordingAuditSink _sink = null!;

    /// <summary>A sink that keeps every line.</summary>
    [SetUp]
    public void SetUp() => _sink = new RecordingAuditSink();

    /// <summary>A call in a turn under the host's policy names the policy, by its class.</summary>
    [Test]
    public async Task ACallInATurnUnderAPolicy_NamesThePolicy()
    {
        AgentEngine engine = Engine(AskBeforeDestructive.Instance);

        await engine.ProcessPromptAsync(engine.StartConversation(), "read the note");

        var expected = new AuditAttribution(EngineName, AuditPrincipal.Unattributed,
            AuditAuthority.OfPolicy(nameof(AskBeforeDestructive)));
        Assert.That(_sink.Records.Single().Attribution, Is.EqualTo(expected));
    }

    /// <summary>A call in a turn of an engine built with no policy says no policy stood in its way.</summary>
    [Test]
    public async Task ACallInATurnWithNoPolicy_SaysNoPolicy()
    {
        AgentEngine engine = Engine(policy: null);

        await engine.ProcessPromptAsync(engine.StartConversation(), "read the note");

        var expected = new AuditAttribution(EngineName, AuditPrincipal.Unattributed, AuditAuthority.NoPolicy);
        Assert.That(_sink.Records.Single().Attribution, Is.EqualTo(expected));
    }

    /// <summary>
    /// A call through the engine's tools with no turn running, as the MCP server makes it, says nothing gated it, and
    /// names no agent, since none ran it.
    /// </summary>
    [Test]
    public async Task ACallWithNoTurn_SaysUngated()
    {
        AgentEngine engine = Engine(AskBeforeDestructive.Instance);
        AIFunction tool = engine.Tools.OfType<AIFunction>().Single(function => function.Name == "ReadNote");

        await tool.InvokeAsync(new AIFunctionArguments());

        Assert.That(_sink.Records.Single().Attribution, Is.EqualTo(AuditAttribution.Ungated));
    }

    /// <summary>In an identity's turn, the agent is the identity, whatever the engine is called.</summary>
    [Test]
    public async Task InAnIdentitysTurn_TheAgentIsTheIdentity()
    {
        AgentEngine engine = Engine(AskBeforeDestructive.Instance);

        using (TurnIdentity.Use(new TurnIdentity("guide", IsDemonstration: false)))
        {
            await foreach (ChatResponseUpdate _ in engine.StreamPromptAsync(engine.StartConversation(), "read it"))
            {
            }
        }

        Assert.That(_sink.Records.Single().Attribution.Agent, Is.EqualTo("guide"));
    }

    /// <summary>In a visitor's turn whose identity has no name, the agent is the engine, never a blank.</summary>
    [Test]
    public async Task InAnUnnamedVisitorsTurn_TheAgentIsTheEngine()
    {
        AgentEngine engine = Engine(AskBeforeDestructive.Instance);
        var unnamed = new TurnIdentity(string.Empty, IsDemonstration: false)
        {
            IsVisitor = true,
            HeldToTheDefault = true
        };

        using (TurnIdentity.Use(unnamed))
            await engine.ProcessPromptAsync(engine.StartConversation(), "read the note");

        Assert.That(_sink.Records.Single().Attribution.Agent, Is.EqualTo(EngineName));
    }

    /// <summary>In a signed-in turn whose identity has no name, the agent is the engine, never a blank.</summary>
    [Test]
    public async Task InAnUnnamedSignedInTurn_TheAgentIsTheEngine()
    {
        AgentEngine engine = Engine(AskBeforeDestructive.Instance);
        var unnamed = new TurnIdentity(string.Empty, IsDemonstration: false) { HeldToTheDefault = true };
        var account = new TurnPrincipal(PrincipalKind.Account, "tenant-1/user-7");

        using (TurnIdentity.Use(unnamed))
        using (TurnPrincipal.Use(account))
            await engine.ProcessPromptAsync(engine.StartConversation(), "read the note");

        Assert.That(_sink.Records.Single().Attribution.Agent, Is.EqualTo(EngineName));
    }

    /// <summary>A call in a turn its host named a principal for says that principal, kind and id as given.</summary>
    [Test]
    public async Task ACallInATurnWithAPrincipal_SaysThePrincipal()
    {
        AgentEngine engine = Engine(AskBeforeDestructive.Instance);

        using (TurnPrincipal.Use(new TurnPrincipal(PrincipalKind.Account, "tenant-1/user-7")))
            await engine.ProcessPromptAsync(engine.StartConversation(), "read the note");

        var expected = new AuditPrincipal(PrincipalKind.Account, "tenant-1/user-7");
        Assert.That(_sink.Records.Single().Attribution.Principal, Is.EqualTo(expected));
    }

    /// <summary>
    /// A visitor's turn is recorded as a visitor's, by the day's visitor tag, even when its host named an account:
    /// a visitor never reads as someone with a key.
    /// </summary>
    [Test]
    public async Task AVisitorsTurnWithAnAccountNamed_IsStillAVisitors()
    {
        AgentEngine engine = Engine(AskBeforeDestructive.Instance);
        var visitor = new TurnIdentity("guide", IsDemonstration: false) { IsVisitor = true };
        var visitorsDay = new UsageTags(null, null, null, Visitor: "v-3f9a");

        using (TurnIdentity.Use(visitor))
        using (TurnPrincipal.Use(new TurnPrincipal(PrincipalKind.Account, "tenant-1/user-7")))
        using (UsageScope.Begin(tags: visitorsDay))
            await engine.ProcessPromptAsync(engine.StartConversation(), "read the note");

        var expected = new AuditPrincipal(PrincipalKind.Visitor, "v-3f9a");
        Assert.That(_sink.Records.Single().Attribution.Principal, Is.EqualTo(expected));
    }

    /// <summary>A call in a turn its host named no one for says unattributed, since the engine doesn't know.</summary>
    [Test]
    public async Task ACallInATurnWithNoPrincipal_SaysUnattributed()
    {
        AgentEngine engine = Engine(AskBeforeDestructive.Instance);

        await engine.ProcessPromptAsync(engine.StartConversation(), "read the note");

        Assert.That(_sink.Records.Single().Attribution.Principal, Is.EqualTo(AuditPrincipal.Unattributed));
    }

    /// <summary>A call in a turn its host gave a cause says that cause, and it is written on the line.</summary>
    [Test]
    public async Task ACallInATurnWithACause_SaysTheCause()
    {
        AgentEngine engine = Engine(AskBeforeDestructive.Instance);

        using (UsageScope.Begin(tags: new UsageTags(null, null, null, Cause: "nightly-check")))
            await engine.ProcessPromptAsync(engine.StartConversation(), "read the note");

        AuditEvent.ToolCall line = _sink.Records.Single();
        Assert.Multiple(() =>
        {
            Assert.That(line.Attribution.Cause, Is.EqualTo("nightly-check"));
            Assert.That(AuditedCall.TextOf(line), Does.Contain("\"cause\":\"nightly-check\""));
        });
    }

    /// <summary>
    /// A turn whose host gave no cause leaves it out of the line, and a session's id is never put in its place.
    /// </summary>
    [Test]
    public async Task ACallInATurnWithNoCause_HasNone_AndNeverTheSessionId()
    {
        AgentEngine engine = Engine(AskBeforeDestructive.Instance);

        using (UsageScope.Begin(host: "api", session: "s-9", turn: 1))
            await engine.ProcessPromptAsync(engine.StartConversation(), "read the note");

        AuditEvent.ToolCall line = _sink.Records.Single();
        Assert.Multiple(() =>
        {
            Assert.That(line.Attribution.Cause, Is.Null);
            Assert.That(AuditedCall.TextOf(line), Does.Not.Contain("cause"));
        });
    }

    /// <summary>
    /// The engine with the note tool under this policy, on a model that reads the note and then answers.
    /// </summary>
    private AgentEngine Engine(IApprovalPolicy? policy)
    {
        var model = new FakeChatClient(
            _ => new ChatResponse(new ChatMessage(ChatRole.Assistant,
                [new FunctionCallContent("c1", "ReadNote")])),
            _ => new ChatResponse(new ChatMessage(ChatRole.Assistant, "It says hello.")));
        return AgentEngine
            .CreateBuilder(new CompositeSkillProvider(), model, TestPaths.Agent(), new EngineLimits())
            .WithName(EngineName).WithToolsets([new NoteTools()]).WithApprovals(policy).WithAudit(_sink).Build();
    }
}
