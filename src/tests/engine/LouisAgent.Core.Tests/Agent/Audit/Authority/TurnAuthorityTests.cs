using LouisAgent.Abstractions.Sessions;
using LouisAgent.Abstractions.Tools;
using LouisAgent.Core.Agent;
using LouisAgent.Core.Agent.Approvals;
using LouisAgent.Core.Audit.Records.Attribution;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Prompting.Providers;
using Microsoft.Extensions.AI;

namespace LouisAgent.Core.Tests.Agent.Audit.Authority;

/// <summary>
/// A call's line says which agent ran it and what let it: the host's policy by its name, no policy at all, or no
/// gate, when the call came from outside any turn, as the MCP server's do.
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

        var expected = new AuditAttribution(EngineName, AuditAuthority.OfPolicy(nameof(AskBeforeDestructive)));
        Assert.That(_sink.Records.Single().Attribution, Is.EqualTo(expected));
    }

    /// <summary>A call in a turn of an engine built with no policy says no policy stood in its way.</summary>
    [Test]
    public async Task ACallInATurnWithNoPolicy_SaysNoPolicy()
    {
        AgentEngine engine = Engine(policy: null);

        await engine.ProcessPromptAsync(engine.StartConversation(), "read the note");

        var expected = new AuditAttribution(EngineName, AuditAuthority.NoPolicy);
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
