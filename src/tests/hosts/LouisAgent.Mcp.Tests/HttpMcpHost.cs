using LouisAgent.Core.Agent.Catalog;
using LouisAgent.Core.Hosting.Builder;
using Microsoft.AspNetCore.Builder;

namespace LouisAgent.Mcp.Tests;

/// <summary>
/// The web host the MCP server runs on over HTTP, for a test that serves it and calls it.
/// </summary>
internal static class HttpMcpHost
{
    /// <summary>The command line that names the HTTP transport.</summary>
    private static readonly string[] OverHttp = ["--Mcp:Transport=http"];

    /// <summary>
    /// The builder of a host with the core tools and only the settings given. The test still says where it listens.
    /// </summary>
    public static WebApplicationBuilder CreateBuilder(params (string Key, string Value)[] settings)
    {
        var builder = (WebApplicationBuilder)McpHost.CreateBuilder(OverHttp);

        // A machine's own MCP settings and hash key are cleared, so they can't decide a test.
        builder.Configuration["Mcp:ApiKey"] = "";
        builder.Configuration["Mcp:Auth"] = "required";
        builder.Configuration["Agent:AuditHashKey"] = "";
        foreach (var (key, value) in settings) builder.Configuration[key] = value;

        builder.AddLouisAgent(agent => agent.Mcp().AddCatalog(AgentCatalog.CoreOnly).Audit(InMemoryAuditSink.Shared));
        return builder;
    }
}
