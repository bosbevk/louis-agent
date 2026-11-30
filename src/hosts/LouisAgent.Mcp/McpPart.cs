using LouisAgent.Core.Agent;
using LouisAgent.Core.Agent.Catalog;
using LouisAgent.Core.Hosting;
using LouisAgent.Core.Hosting.Builder;
using LouisAgent.Mcp.Tools;
using LouisAgent.Mcp.Transport;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol.Server;

namespace LouisAgent.Mcp;

/// <summary>
/// The MCP server as a part of the program's own host (F140.2): the MCP SDK's server, its transport, the agent's tools
/// and the packs' feeds, registered on the builder's <c>Services</c>, so the server runs on that one host.
/// </summary>
/// <remarks>
/// Louis's pick C2 of #604's review: "Make removing this second host an explicit F140.2 requirement. Its registration
/// phase must allow the MCP SDK to register its services on the original builder, so the MCP server can run from the
/// same host." The tool host is built from the host's catalogue and services the first time a tool asks, and never a
/// context, since a tool host has no model. The transport is the one <c>MCP_TRANSPORT</c> names, read after the
/// <c>.env</c> files are loaded; <see cref="McpHost.CreateBuilder"/> picks the host to match it.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0137-a-host-composes-through-one-builder.md">ADR 0137: a host composes through one builder</seealso>
public static class McpPart
{
    /// <summary>Serves the agent's tools to an MCP client, over the transport the settings name.</summary>
    public static LouisAgentBuilder Mcp(this LouisAgentBuilder agent)
    {
        Register(agent.Services, McpTransportSetting.Parse(Environment.GetEnvironmentVariable("MCP_TRANSPORT")));
        return agent;
    }

    /// <summary>
    /// The MCP SDK's server on the host's services: the tool host, the transport, the skills' tools, and every tool
    /// and feed the catalogue publishes, kept in sync as the agent builds, approves or rejects tools.
    /// </summary>
    internal static void Register(IServiceCollection services, McpTransport transport)
    {
        services.AddSingleton(provider => AgentHost.BuildToolHost(provider.GetRequiredService<AgentCatalog>(),
            provider.GetRequiredService<HostServices>()));
        var server = services.AddMcpServer().WithTools<SkillsToolProvider>();
        if (transport == McpTransport.Http) server.WithHttpTransport();
        else server.WithStdioServerTransport();
        services.AddOptions<McpServerOptions>().PostConfigure<AgentEngine, AgentCatalog>(McpPrimitives.Add);
    }
}
