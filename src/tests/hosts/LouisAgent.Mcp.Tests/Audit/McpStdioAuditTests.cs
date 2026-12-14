using LouisAgent.Abstractions.Sessions;
using LouisAgent.Core.Agent.Catalog;
using LouisAgent.Core.Audit.Records;
using LouisAgent.Core.Audit.Records.Attribution;
using LouisAgent.Core.Hosting.Builder;
using LouisAgent.Testing.Audit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using ModelContextProtocol.Client;
using ModelContextProtocol.Server;

namespace LouisAgent.Mcp.Tests.Audit;

/// <summary>
/// The MCP server's record over stdio, where the client that started the server sends no key. Its line names the
/// person at this machine, not an anonymous caller.
/// </summary>
[NonParallelizable]
public class McpStdioAuditTests
{
    /// <summary>The catalogue the server publishes: the tools every host proves its record on.</summary>
    private static readonly AgentCatalog Catalog = new([], [HostAuditTools.Pack]);

    /// <summary>A stdio call sends no key, and its line names the person at this machine.</summary>
    [Test]
    public async Task OverStdio_ACallTakesNoKey_AndNamesThePersonAtThisMachine()
    {
        var sink = new InMemoryAuditSink();
        var builder = McpHost.CreateBuilder([]);
        builder.AddLouisAgent(agent => agent.Mcp().AddCatalog(Catalog).Audit(sink));
        using var host = ((HostApplicationBuilder)builder).Build();
        var options = host.Services.GetRequiredService<IOptions<McpServerOptions>>().Value;

        await using var mcp = await InMemoryMcp.StartAsync(options, host.Services);
        await mcp.Client.CallToolAsync(nameof(HostAuditTools.LookAtTheDesk));

        var named = sink.Records.Select(line => line.Attribution.Principal).ToList();
        Assert.That(named, Is.Not.Empty, "no line names anyone");
        Assert.That(named, Is.All.EqualTo(new AuditPrincipal(PrincipalKind.PersonAtThisMachine, Environment.UserName)));
    }
}
