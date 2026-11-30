using System.Net;
using LouisAgent.Core.Agent;
using LouisAgent.Core.Agent.Catalog;
using LouisAgent.Core.Hosting.Builder;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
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
    /// <summary>The MCP key the HTTP test's server takes.</summary>
    private const string McpKey = "mcp-key-for-the-tests";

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
    /// Over HTTP the server is behind the key before it maps MCP: a call without the key is turned away and one with
    /// it reaches the server; and the host is disposed once the run ends.
    /// </summary>
    [Test]
    public async Task OverHttp_TheKeyComesFirst_AndTheHostIsDisposedAfter()
    {
        Environment.SetEnvironmentVariable("MCP_TRANSPORT", "http");
        string? key = Environment.GetEnvironmentVariable("MCP_API_KEY");
        string? auth = Environment.GetEnvironmentVariable("AGENT_AUTH");
        Environment.SetEnvironmentVariable("MCP_API_KEY", McpKey);
        // Cleared, so a machine with AGENT_AUTH=off, which opens the server on purpose, can't make the key's test pass.
        Environment.SetEnvironmentVariable("AGENT_AUTH", null);
        try
        {
            var builder = (WebApplicationBuilder)McpHost.CreateBuilder([]);
            builder.WebHost.UseTestServer();
            builder.AddLouisAgent(agent => agent.Mcp().AddCatalog(AgentCatalog.CoreOnly));
            var disposed = new DisposeRecord();
            builder.Services.AddSingleton(_ => disposed);
            HttpStatusCode? without = null, with = null;

            await builder.RunMcpAsync(async host =>
            {
                host.Services.GetRequiredService<DisposeRecord>();
                await host.StartAsync();
                using var client = ((WebApplication)host).GetTestClient();
                without = (await client.PostAsync("/", new StringContent("{}"))).StatusCode;
                var keyed = new HttpRequestMessage(HttpMethod.Post, "/") { Content = new StringContent("{}") };
                keyed.Headers.Add("x-api-key", McpKey);
                with = (await client.SendAsync(keyed)).StatusCode;
                await host.StopAsync();
            });

            Assert.Multiple(() =>
            {
                Assert.That(without, Is.EqualTo(HttpStatusCode.Unauthorized));
                Assert.That(with, Is.Not.EqualTo(HttpStatusCode.Unauthorized), "the key reaches the server");
                Assert.That(disposed.Done, Is.True, "the host was disposed");
            });
        }
        finally
        {
            Environment.SetEnvironmentVariable("MCP_API_KEY", key);
            Environment.SetEnvironmentVariable("AGENT_AUTH", auth);
        }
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

    /// <summary>Something the host holds, which notes when the host disposes it.</summary>
    private sealed class DisposeRecord : IDisposable
    {
        /// <summary>Whether the host has let it go.</summary>
        public bool Done { get; private set; }

        /// <summary>Notes that the host let it go.</summary>
        public void Dispose() => Done = true;
    }
}
