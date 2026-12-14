using System.Net;
using LouisAgent.Core.Agent;
using LouisAgent.Core.Agent.Catalog;
using LouisAgent.Core.Config.Settings;
using LouisAgent.Core.Hosting.Builder;
using LouisAgent.Mcp.Config;
using LouisAgent.Testing.Settings;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using ModelContextProtocol.Server;

namespace LouisAgent.Mcp.Tests.Hosting;

/// <summary>
/// The MCP server runs on the program's one host: the builder is the one the transport needs, the MCP SDK, the tool
/// host and the catalogue's tools are registered on its own services, so nothing builds a second host, and over HTTP
/// it is behind its own key, read from the host's <c>Mcp</c> settings.
/// </summary>
[NonParallelizable]
public class McpOnTheBuilderTests
{
    /// <summary>The MCP key the HTTP test's server takes.</summary>
    private const string McpKey = "mcp-key-for-the-tests";

    /// <summary>A lasting hash key, as <c>Agent:AuditHashKey</c> takes one: base64 of 32 bytes.</summary>
    private static readonly string LastingHashKey = Convert.ToBase64String(new byte[32]);

    /// <summary>The command line that names the HTTP transport.</summary>
    private static readonly string[] OverHttp = ["--Mcp:Transport=http"];

    private string? _transport;

    /// <summary>Keeps the transport the machine had, and clears it so it can't decide a test.</summary>
    [SetUp]
    public void KeepTheTransport()
    {
        _transport = Environment.GetEnvironmentVariable("Mcp__Transport");
        Environment.SetEnvironmentVariable("Mcp__Transport", null);
    }

    /// <summary>Puts the transport back.</summary>
    [TearDown]
    public void PutTheTransportBack() => Environment.SetEnvironmentVariable("Mcp__Transport", _transport);

    /// <summary>The MCP server's section, its key and transport among it, is recorded with its options type.</summary>
    [Test]
    public void TheMcpSection_IsRecorded()
    {
        var agent = new LouisAgentBuilder();

        agent.Mcp();

        Assert.That(Sections.BoundIn(agent.Services),
            Is.EqualTo(new[] { new BoundSection(McpSettings.Section, typeof(McpSettings)) }));
    }

    /// <summary>Stdio, the default, is served from .NET's console host, and HTTP from a web host.</summary>
    [TestCase(new string[0], typeof(HostApplicationBuilder))]
    [TestCase(new[] { "--Mcp:Transport=http" }, typeof(WebApplicationBuilder))]
    public void TheBuilder_IsTheOneTheTransportNeeds(string[] args, Type builder) =>
        Assert.That(McpHost.CreateBuilder(args), Is.InstanceOf(builder));

    /// <summary>
    /// Over HTTP the server is behind the key in <c>Mcp:ApiKey</c> before it maps MCP: a call without the key is
    /// turned away and one with it reaches the server; and the host is disposed once the run ends.
    /// </summary>
    [Test]
    public async Task OverHttp_TheKeyComesFirst_AndTheHostIsDisposedAfter()
    {
        var builder = HttpBuilder(("Mcp:ApiKey", McpKey));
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

    /// <summary>
    /// The MCP server has its own key: with none in <c>Mcp:ApiKey</c> it won't start over HTTP, naming that setting,
    /// even when the API's key is set.
    /// </summary>
    [Test]
    public void OverHttp_WithoutItsOwnKey_ItWontStart_EvenWithTheApisKey()
    {
        var builder = HttpBuilder(("Api:ApiKey", "the-apis-key"));

        var refused = Assert.ThrowsAsync<InvalidOperationException>(() => builder.RunMcpAsync(_ => Task.CompletedTask));

        Assert.That(refused!.Message, Does.Contain("Mcp:ApiKey"));
    }

    /// <summary>
    /// With <c>Mcp:Auth</c> off and no lasting hash key, the server starts over HTTP without a key, on purpose, and a
    /// call without one reaches it.
    /// </summary>
    [Test]
    public void OverHttp_WithAuthOff_ItStartsWithoutAKey()
    {
        var builder = HttpBuilder(("Mcp:Auth", "off"));
        HttpStatusCode? without = null;

        Assert.DoesNotThrowAsync(() => builder.RunMcpAsync(async host =>
        {
            await host.StartAsync();
            using var client = ((WebApplication)host).GetTestClient();
            without = (await client.PostAsync("/", new StringContent("{}"))).StatusCode;
            await host.StopAsync();
        }));
        Assert.That(without, Is.Not.EqualTo(HttpStatusCode.Unauthorized), "a call without a key reaches the server");
    }

    /// <summary>
    /// With <c>Mcp:Auth</c> off the server names no caller, so it won't start over HTTP while a lasting hash key is
    /// set, and says both settings.
    /// </summary>
    [Test]
    public void OverHttp_WithAuthOff_AndALastingHashKey_ItWontStart_NamingBothSettings()
    {
        var builder = HttpBuilder(("Mcp:Auth", "off"), ("Agent:AuditHashKey", LastingHashKey));

        var refused = Assert.ThrowsAsync<InvalidOperationException>(() => builder.RunMcpAsync(_ => Task.CompletedTask));

        Assert.That(refused!.Message, Does.Contain("Mcp:Auth").And.Contain("Agent:AuditHashKey"));
    }

    /// <summary>
    /// The web host the HTTP transport builds, on a test server, with the core tools and only the settings given: a
    /// machine's own MCP settings and hash key are cleared, so they can't decide a test.
    /// </summary>
    private static WebApplicationBuilder HttpBuilder(params (string Key, string Value)[] settings)
    {
        var builder = (WebApplicationBuilder)McpHost.CreateBuilder(OverHttp);
        builder.WebHost.UseTestServer();
        builder.Configuration["Mcp:ApiKey"] = "";
        builder.Configuration["Mcp:Auth"] = "required";
        builder.Configuration["Agent:AuditHashKey"] = "";
        foreach (var (key, value) in settings) builder.Configuration[key] = value;
        builder.AddLouisAgent(agent => agent.Mcp().AddCatalog(AgentCatalog.CoreOnly).Audit(InMemoryAuditSink.Shared));
        return builder;
    }

    /// <summary>
    /// The MCP SDK's server, and the tools it publishes, are on the program's own host: its options there hold the
    /// tools of a tool host built from that host's catalogue.
    /// </summary>
    [Test]
    public void TheServer_IsOnTheProgramsOwnHost_WithTheCataloguesTools()
    {
        var builder = McpHost.CreateBuilder([]);
        builder.AddLouisAgent(agent => agent.Mcp().AddCatalog(AgentCatalog.CoreOnly).Audit(InMemoryAuditSink.Shared));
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
