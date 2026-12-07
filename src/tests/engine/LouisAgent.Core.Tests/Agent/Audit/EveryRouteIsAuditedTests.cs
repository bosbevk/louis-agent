using LouisAgent.Abstractions.Tools;
using LouisAgent.Core.Agent;
using LouisAgent.Core.Agent.Audit;
using LouisAgent.Core.Audit.Records;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Prompting.Providers;
using Microsoft.Extensions.AI;

namespace LouisAgent.Core.Tests.Agent.Audit;

/// <summary>
/// Every way a tool is reached goes through the audit once: the model's tool loop calls each tool the engine holds,
/// and each of those is audited exactly once, so a call is never missed and never recorded twice. The MCP server's
/// route, which publishes the same list, is held beside it, in the MCP server's tests.
/// </summary>
public class EveryRouteIsAuditedTests
{
    /// <summary>An effect that writes a note.</summary>
    private sealed class NoteTools
    {
        /// <summary>Writes a note.</summary>
        [System.ComponentModel.Description("Writes a note")]
        [ToolEffect(ReadOnly = false, Destructive = true, Idempotent = false, OpenWorld = false)]
        public string WriteNote() => "written";
    }

    /// <summary>An effect the model calls through the tool loop is one start and one end, in that order.</summary>
    [Test]
    public async Task AnEffectThroughTheToolLoop_IsOneStartAndOneEnd()
    {
        var sink = new RecordingAuditSink();
        var model = new FakeChatClient(
            _ => new ChatResponse(new ChatMessage(ChatRole.Assistant,
                [new FunctionCallContent("call_1", "WriteNote")])),
            _ => new ChatResponse(new ChatMessage(ChatRole.Assistant, "Written.")));
        AgentEngine engine = Engine(model).WithToolsets([new NoteTools()]).WithAudit(sink).Build();

        await engine.ProcessPromptAsync(engine.StartConversation(), "write the note");

        var records = sink.Records.Select(record => (record.Tool, record.Stage, record.Outcome));
        (string, AuditStage, AuditOutcome?)[] startThenEnd =
        [
            ("WriteNote", AuditStage.Started, null),
            ("WriteNote", AuditStage.Ended, AuditOutcome.Ran)
        ];
        Assert.That(records, Is.EqualTo(startThenEnd));
    }

    /// <summary>
    /// Every tool the engine holds, its own clock and skill tools with the session's, is audited, and none twice, so
    /// any route that calls the engine's tools records each call once.
    /// </summary>
    [Test]
    public void EveryToolTheEngineHolds_IsAuditedOnce()
    {
        AgentEngine engine = Engine(new FakeChatClient()).WithAudit(InMemoryAuditSink.Shared).Build();

        var tools = engine.Tools.OfType<AIFunction>().ToList();
        Assert.Multiple(() =>
        {
            Assert.That(tools, Is.Not.Empty);
            Assert.That(tools, Is.All.InstanceOf<AuditedTool>());
            Assert.That(tools.OfType<AuditedTool>().Select(tool => tool.Inner), Has.None.InstanceOf<AuditedTool>());
        });
    }

    /// <summary>An engine over this model, with every tool core gives an engine of its own.</summary>
    private static AgentEngineBuilder Engine(IChatClient model) =>
        AgentEngine.CreateBuilder(new MarkdownSkillProvider(TestPaths.SampleSkills), model, TestPaths.Agent(),
            new EngineLimits());
}
