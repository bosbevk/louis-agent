using LouisAgent.Abstractions.Tools;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Agent;
using LouisAgent.Core.Agent.Catalog;
using LouisAgent.Core.Agent.Tools.Origins;
using LouisAgent.Core.Audit.Records;
using LouisAgent.Core.Audit.Sinks;
using LouisAgent.Core.Prompting.Providers;
using Microsoft.Extensions.AI;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace LouisAgent.Mcp.Tests.Tools;

/// <summary>
/// The MCP server publishes each tool's effect as MCP's four annotations, read from the tool's function, so a client
/// sees what a tool does to the world.
/// </summary>
[TestFixture]
public class EngineToolSyncTests
{
    /// <summary>A declared read is published read-only, idempotent and closed-world, and never destructive.</summary>
    [Test]
    public async Task ADeclaredRead_IsPublishedWithItsFourHints()
    {
        var read = await PublishedAnnotationsOf(nameof(EffectTools.ReadNotes));

        Assert.Multiple(() =>
        {
            Assert.That(read?.ReadOnlyHint, Is.True);
            Assert.That(read?.DestructiveHint, Is.False);
            Assert.That(read?.IdempotentHint, Is.True);
            Assert.That(read?.OpenWorldHint, Is.False);
        });
    }

    /// <summary>
    /// A declared effect is published destructive and open-world, as it says, with the other two hints.
    /// </summary>
    [Test]
    public async Task ADeclaredEffect_IsPublishedDestructiveAndOpenWorld()
    {
        var write = await PublishedAnnotationsOf(nameof(EffectTools.SendNote));

        Assert.Multiple(() =>
        {
            Assert.That(write?.ReadOnlyHint, Is.False);
            Assert.That(write?.DestructiveHint, Is.True);
            Assert.That(write?.IdempotentHint, Is.False);
            Assert.That(write?.OpenWorldHint, Is.True);
        });
    }

    /// <summary>
    /// An effect a client calls over MCP goes through the audit as the model's tool loop does: one start, then one
    /// end, since the server publishes the engine's own audited tools.
    /// </summary>
    [Test]
    public async Task AnEffectCalledOverMcp_IsOneStartAndOneEnd()
    {
        var sink = new InMemoryAuditSink();
        await using var mcp = await InMemoryMcp.StartAsync(Published(sink));

        await mcp.Client.CallToolAsync(nameof(EffectTools.SendNote));

        var records = sink.Records.Select(record => (record.Tool, record.Stage, record.Outcome));
        (string, AuditStage, AuditOutcome?)[] startThenEnd =
        [
            (nameof(EffectTools.SendNote), AuditStage.Started, null),
            (nameof(EffectTools.SendNote), AuditStage.Ended, AuditOutcome.Ran)
        ];
        Assert.That(records, Is.EqualTo(startThenEnd));
    }

    /// <summary>
    /// A tool another server gave the engine is never given out again: a client sees ours beside it, and calling it by
    /// name runs nothing.
    /// </summary>
    [Test]
    public async Task AnotherServersTool_IsNotPublished()
    {
        int runs = 0;
        var marked = new AIFunctionFactoryOptions
        {
            Name = "gate_look",
            AdditionalProperties = new Dictionary<string, object?> { [ToolOrigin.Key] = new ToolOrigin("gate") },
        };
        AIFunction theirs = AIFunctionFactory.Create(() => ++runs, marked);
        await using var mcp = await InMemoryMcp.StartAsync(Published(InMemoryAuditSink.Shared, theirs));

        var listed = await mcp.Client.ListToolsAsync();
        Exception? called = Assert.CatchAsync(async () => await mcp.Client.CallToolAsync("gate_look"));

        Assert.Multiple(() =>
        {
            Assert.That(listed.Select(tool => tool.Name),
                Is.SupersetOf(new[] { nameof(EffectTools.ReadNotes), nameof(EffectTools.SendNote) })
                    .And.Not.Contains("gate_look"));
            Assert.That(called, Is.Not.Null);
            Assert.That(runs, Is.Zero);
        });
    }

    /// <summary>
    /// The annotations a client reads for one of <see cref="EffectTools"/>' tools, from a running server.
    /// </summary>
    private static async Task<ToolAnnotations?> PublishedAnnotationsOf(string name)
    {
        await using var mcp = await InMemoryMcp.StartAsync(Published(InMemoryAuditSink.Shared));

        var listed = await mcp.Client.ListToolsAsync();
        return listed.Single(tool => tool.Name == name).ProtocolTool.Annotations;
    }

    /// <summary>
    /// The server's options, publishing an engine over <see cref="EffectTools"/>, and any tool already made, that keeps
    /// this audit.
    /// </summary>
    private static McpServerOptions Published(IAuditSink audit, params AIFunction[] ready)
    {
        var engine = AgentEngine.CreateBuilder(new CompositeSkillProvider(), new FakeChatClient(), TestPaths.Agent(),
                new EngineLimits())
            .WithToolsets([new EffectTools(), .. ready]).WithAudit(audit).Build();
        var options = new McpServerOptions();
        McpPrimitives.Add(options, engine, AgentCatalog.CoreOnly);
        return options;
    }

    /// <summary>Two tools, one declaring a read and one an effect that reaches past this machine.</summary>
    private sealed class EffectTools
    {
        /// <summary>Reads the notes and changes nothing.</summary>
        [ToolEffect(ReadOnly = true, Idempotent = true, OpenWorld = false)]
        public string ReadNotes() => "the notes";

        /// <summary>Sends a note away, which can't be taken back.</summary>
        [ToolEffect(ReadOnly = false, Destructive = true, Idempotent = false, OpenWorld = true)]
        public string SendNote() => "done";
    }
}
