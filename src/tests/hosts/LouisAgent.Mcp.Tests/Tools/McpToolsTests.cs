using LouisAgent.Core.Agent;
using LouisAgent.Core.Agent.Catalog;
using LouisAgent.Core.Hosting.Builder;
using LouisAgent.Mcp.Tools;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using ModelContextProtocol.Server;

namespace LouisAgent.Mcp.Tests.Tools;

/// <summary>
/// Every tool the MCP server publishes is one of the engine's, which the audit records, except the one the server
/// serves of its own: the agent's guidance, read from memory with no effect. A second tool of the server's own fails
/// here until it is recorded or named.
/// </summary>
[NonParallelizable]
public class McpToolsTests
{
    /// <summary>
    /// The server's own tools, outside the engine's audit record, by the name a client sees: the SDK publishes
    /// <see cref="SkillsToolProvider.GetSkillDocumentation"/> in snake case.
    /// </summary>
    private static readonly string[] OwnTools = ["get_skill_documentation"];

    /// <summary>The transport the environment named before the test, put back after it.</summary>
    private string? _transport;

    /// <summary>Clears the transport, so the server is built over stdio, as a local client starts it.</summary>
    [SetUp]
    public void KeepTheTransport()
    {
        _transport = Environment.GetEnvironmentVariable("Mcp__Transport");
        Environment.SetEnvironmentVariable("Mcp__Transport", null);
    }

    /// <summary>Puts the environment's transport back.</summary>
    [TearDown]
    public void PutTheTransportBack() => Environment.SetEnvironmentVariable("Mcp__Transport", _transport);

    /// <summary>
    /// Of everything a client can call, only the guidance is not one of the engine's tools, so every other call goes
    /// through the audit.
    /// </summary>
    [Test]
    public void EveryPublishedTool_IsTheEnginesOrNamedAsTheServersOwn()
    {
        var builder = McpHost.CreateBuilder([]);
        builder.AddLouisAgent(agent => agent.Mcp().AddCatalog(AgentCatalog.CoreOnly).Audit(InMemoryAuditSink.Shared));
        using var host = ((HostApplicationBuilder)builder).Build();

        var published = host.Services.GetRequiredService<IOptions<McpServerOptions>>().Value.ToolCollection!
            .Select(tool => tool.ProtocolTool.Name);
        var engines = host.Services.GetRequiredService<AgentEngine>().Tools.Select(tool => tool.Name);

        Assert.That(published.Except(engines), Is.EquivalentTo(OwnTools));
    }
}
