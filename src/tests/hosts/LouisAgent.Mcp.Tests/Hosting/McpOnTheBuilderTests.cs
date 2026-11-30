using LouisAgent.Core.Agent;
using LouisAgent.Core.Agent.Catalog;
using LouisAgent.Core.Hosting.Builder;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using ModelContextProtocol.Server;

namespace LouisAgent.Mcp.Tests.Hosting;

/// <summary>
/// The MCP server runs on the program's one host (F140.2, Louis's pick C2 of #604's review: "Make removing this second
/// host an explicit F140.2 requirement"): the builder is the one the transport needs, and the MCP SDK, the tool host
/// and the catalogue's tools are registered on its own services, so nothing builds a second host.
/// </summary>
[NonParallelizable]
public class McpOnTheBuilderTests
{
    private string? _transport;

    /// <summary>Keeps the transport the machine had.</summary>
    [SetUp]
    public void KeepTheTransport() => _transport = Environment.GetEnvironmentVariable("MCP_TRANSPORT");

    /// <summary>Puts the transport back.</summary>
    [TearDown]
    public void PutTheTransportBack() => Environment.SetEnvironmentVariable("MCP_TRANSPORT", _transport);

    /// <summary>Stdio, the default, is served from .NET's console host, and HTTP from a web host.</summary>
    [TestCase(null, typeof(HostApplicationBuilder))]
    [TestCase("http", typeof(WebApplicationBuilder))]
    public void TheBuilder_IsTheOneTheTransportNeeds(string? transport, Type builder)
    {
        Environment.SetEnvironmentVariable("MCP_TRANSPORT", transport);

        Assert.That(McpHost.CreateBuilder([]), Is.InstanceOf(builder));
    }

    /// <summary>
    /// The MCP SDK's server, and the tools it publishes, are on the program's own host: its options there hold the
    /// tools of a tool host built from that host's catalogue.
    /// </summary>
    [Test]
    public void TheServer_IsOnTheProgramsOwnHost_WithTheCataloguesTools()
    {
        Environment.SetEnvironmentVariable("MCP_TRANSPORT", null);
        var builder = McpHost.CreateBuilder([]);
        builder.AddLouisAgent(agent => agent.Mcp().AddCatalog(AgentCatalog.CoreOnly));
        using var host = ((HostApplicationBuilder)builder).Build();

        var tools = host.Services.GetRequiredService<IOptions<McpServerOptions>>().Value.ToolCollection;
        var engine = host.Services.GetRequiredService<AgentEngine>();

        Assert.Multiple(() =>
        {
            Assert.That(tools, Is.Not.Null.And.Not.Empty, "the catalogue's tools are published");
            Assert.That(tools!.Select(tool => tool.ProtocolTool.Name),
                Is.SupersetOf(engine.Tools.Select(tool => tool.Name)), "from this host's own tool host");
        });
    }
}
