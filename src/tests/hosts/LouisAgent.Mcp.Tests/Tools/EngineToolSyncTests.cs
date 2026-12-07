using LouisAgent.Abstractions.Tools;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Agent;
using LouisAgent.Core.Agent.Catalog;
using LouisAgent.Core.Prompting.Providers;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace LouisAgent.Mcp.Tests.Tools;

/// <summary>
/// The MCP server publishes each tool's effect as MCP's four annotations, read from the tool's function, so a client
/// sees what a tool does to the world; a tool that declared nothing is published as destructive and open-world.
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
    /// A tool that declared nothing is published with MCP's defaults, not with no annotations at all.
    /// </summary>
    [Test]
    public async Task AnUndeclaredTool_IsPublishedDestructiveAndOpenWorld()
    {
        var undeclared = await PublishedAnnotationsOf(nameof(EffectTools.Undeclared));

        Assert.Multiple(() =>
        {
            Assert.That(undeclared?.ReadOnlyHint, Is.False);
            Assert.That(undeclared?.DestructiveHint, Is.True);
            Assert.That(undeclared?.IdempotentHint, Is.False);
            Assert.That(undeclared?.OpenWorldHint, Is.True);
        });
    }

    /// <summary>
    /// The annotations a client reads for one of <see cref="EffectTools"/>' tools, from a running server.
    /// </summary>
    private static async Task<ToolAnnotations?> PublishedAnnotationsOf(string name)
    {
        var engine = AgentEngine.CreateBuilder(new CompositeSkillProvider(), new FakeChatClient(), TestPaths.Agent(),
                new EngineLimits())
            .WithToolsets([new EffectTools()]).WithAudit(InMemoryAuditSink.Shared).Build();
        var options = new McpServerOptions();
        McpPrimitives.Add(options, engine, AgentCatalog.CoreOnly);
        await using var mcp = await InMemoryMcp.StartAsync(options);

        var listed = await mcp.Client.ListToolsAsync();
        return listed.Single(tool => tool.Name == name).ProtocolTool.Annotations;
    }

    /// <summary>Two tools, one declaring a read and one declaring nothing.</summary>
    private sealed class EffectTools
    {
        /// <summary>Reads the notes and changes nothing.</summary>
        [ToolEffect(ReadOnly = true, Idempotent = true, OpenWorld = false)]
        public string ReadNotes() => "the notes";

        /// <summary>Declares nothing.</summary>
        public string Undeclared() => "done";
    }
}
