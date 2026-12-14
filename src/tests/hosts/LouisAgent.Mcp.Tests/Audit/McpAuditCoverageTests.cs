using LouisAgent.Abstractions.Sessions;
using LouisAgent.Core.Agent.Catalog;
using LouisAgent.Core.Audit.Records;
using LouisAgent.Core.Audit.Records.Attribution;
using LouisAgent.Core.Hosting.Builder;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using ModelContextProtocol.Client;
using ModelContextProtocol.Server;

namespace LouisAgent.Mcp.Tests.Audit;

/// <summary>
/// The MCP server's record, through the protocol a client speaks: over HTTP each call names the key the request
/// brought, or no one with <c>Mcp:Auth</c> off, and over stdio the person at this machine, whose client started the
/// server. No call is asked about, so each is ungated: a record is not an approval. The server's own guidance,
/// <c>get_skill_documentation</c>, is the one tool a client can call that leaves no line.
/// </summary>
/// <param name="route">How the client reaches the server.</param>
[TestFixture(McpRoute.HttpWithTheKey)]
[TestFixture(McpRoute.HttpOpen)]
[TestFixture(McpRoute.Stdio)]
[NonParallelizable]
public class McpAuditCoverageTests(McpAuditCoverageTests.McpRoute route) : HostAuditContract
{
    /// <summary>How a client reaches the MCP server.</summary>
    public enum McpRoute
    {
        /// <summary>Over HTTP, bringing the server's key.</summary>
        HttpWithTheKey,

        /// <summary>Over HTTP to a server whose key check is off on purpose.</summary>
        HttpOpen,

        /// <summary>Over stdio, the client having started the server as its child.</summary>
        Stdio,
    }

    /// <summary>The server's key, which the keyed route's client brings.</summary>
    private const string McpKey = "mcp-key-for-the-audit";

    /// <summary>The server's own guidance tool, by the name a client sees.</summary>
    private const string Guidance = "get_skill_documentation";

    /// <summary>The command line that names the HTTP transport.</summary>
    private static readonly string[] OverHttp = ["--Mcp:Transport=http"];

    /// <summary>The catalogue the server publishes: the tools every host proves its record on.</summary>
    private static readonly AgentCatalog Catalog = new([], [HostAuditTools.Pack]);

    /// <summary>This fixture's own record.</summary>
    private readonly InMemoryAuditSink _sink = new();

    /// <summary>The transport the environment named before the test, put back after it.</summary>
    private string? _transport;

    /// <inheritdoc />
    protected override IReadOnlyList<AuditEvent> Lines => [.. _sink.Records, .. _sink.Decisions];

    /// <inheritdoc />
    protected override AuditPrincipal ExpectedPrincipal =>
        route switch
        {
            McpRoute.HttpWithTheKey => new AuditPrincipal(PrincipalKind.SharedKey, "Mcp:ApiKey"),
            McpRoute.HttpOpen => AuditPrincipal.Unattributed,
            _ => new AuditPrincipal(PrincipalKind.PersonAtThisMachine, Environment.UserName),
        };

    /// <inheritdoc />
    protected override AuditAuthority ExpectedAuthority => AuditAuthority.Ungated;

    /// <summary>Clears the transport, so only the route decides how the server is built.</summary>
    [SetUp]
    public void KeepTheTransport()
    {
        _transport = Environment.GetEnvironmentVariable("Mcp__Transport");
        Environment.SetEnvironmentVariable("Mcp__Transport", null);
    }

    /// <summary>Puts the environment's transport back.</summary>
    [TearDown]
    public void PutTheTransportBack() => Environment.SetEnvironmentVariable("Mcp__Transport", _transport);

    /// <inheritdoc />
    protected override Task CallAReadAsync() => CallAsync(Read);

    /// <inheritdoc />
    protected override Task CallAQuietEffectAsync() => CallAsync(QuietEffect);

    /// <summary>The server's own guidance is read from memory and changes nothing, so its call leaves no line.</summary>
    [Test]
    public async Task TheServersOwnGuidance_LeavesNoLine()
    {
        await CallAsync(Guidance);

        Assert.That(Lines, Is.Empty);
    }

    /// <summary>Has the route's client call this tool on a server of its own, and waits for the answer.</summary>
    private Task CallAsync(string tool) =>
        route == McpRoute.Stdio ? CallOverStdioAsync(tool) : CallOverHttpAsync(tool);

    /// <summary>
    /// Builds the server as a stdio program does, through <see cref="McpHost.CreateBuilder"/>, and has a client on a
    /// pair of pipes, as stdio carries it, call the tool on a server made from that host's options and services.
    /// </summary>
    private async Task CallOverStdioAsync(string tool)
    {
        var builder = McpHost.CreateBuilder([]);
        builder.AddLouisAgent(agent => agent.Mcp().AddCatalog(Catalog).Audit(_sink));
        using var host = ((HostApplicationBuilder)builder).Build();
        var options = host.Services.GetRequiredService<IOptions<McpServerOptions>>().Value;

        await using var mcp = await InMemoryMcp.StartAsync(options, host.Services);
        await mcp.Client.CallToolAsync(tool);
    }

    /// <summary>
    /// Runs the server as an HTTP program does, on a test server, behind its key or open on purpose, and has a client
    /// call the tool over HTTP, bringing the key on the keyed route.
    /// </summary>
    private async Task CallOverHttpAsync(string tool)
    {
        bool keyed = route == McpRoute.HttpWithTheKey;
        var builder = (WebApplicationBuilder)McpHost.CreateBuilder(OverHttp);
        builder.WebHost.UseTestServer();
        builder.Configuration["Mcp:ApiKey"] = keyed ? McpKey : "";
        builder.Configuration["Mcp:Auth"] = keyed ? "required" : "off";
        builder.Configuration["Agent:AuditHashKey"] = "";
        builder.AddLouisAgent(agent => agent.Mcp().AddCatalog(Catalog).Audit(_sink));

        await builder.RunMcpAsync(async host =>
        {
            await host.StartAsync();
            using var http = ((WebApplication)host).GetTestClient();
            var headers = new Dictionary<string, string>();
            if (keyed) headers["x-api-key"] = McpKey;
            var transport = new HttpClientTransportOptions
            {
                Endpoint = http.BaseAddress!,
                TransportMode = HttpTransportMode.StreamableHttp,
                AdditionalHeaders = headers,
            };
            await using (var client = await McpClient.CreateAsync(new HttpClientTransport(transport, http)))
                await client.CallToolAsync(tool);
            await host.StopAsync();
        });
    }
}
