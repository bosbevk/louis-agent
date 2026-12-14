using LouisAgent.Core.Agent;
using LouisAgent.Core.Agent.Catalog;
using LouisAgent.Core.Config.Settings;
using LouisAgent.Core.Hosting;
using LouisAgent.Core.Hosting.Builder;
using LouisAgent.Mcp.Config;
using LouisAgent.Mcp.Tools;
using LouisAgent.Mcp.Transport;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using ModelContextProtocol.Server;

namespace LouisAgent.Mcp;

/// <summary>
/// The MCP server as a part of the program's own host: the MCP SDK's server, its transport, the agent's tools and the
/// packs' feeds, registered on the builder's <c>Services</c>, so the server runs on that one host.
/// </summary>
/// <remarks>
/// The tool host is built from the host's catalogue and services the first time a tool asks, and never a context,
/// since a tool host has no model. The transport is the one <see cref="McpHost.CreateBuilder"/> made the host for,
/// from <c>Mcp:Transport</c>, so the server and its host always agree.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0137-a-host-composes-through-one-builder.md">ADR 0137: a host composes through one builder</seealso>
public static class McpPart
{
    /// <summary>Serves the agent's tools to an MCP client, over the transport the settings name.</summary>
    public static LouisAgentBuilder Mcp(this LouisAgentBuilder agent)
    {
        SettingsSection.Bind<McpSettings>(agent.Services, McpSettings.Section);
        Register(agent.Services, ChosenTransport.On(agent.Services));
        return agent;
    }

    /// <summary>
    /// The MCP SDK's server on the host's services: the tool host, the transport, the skills' tools, the filter that
    /// names each call's caller for the audit record, and every tool and feed the catalogue publishes, kept in sync as
    /// the agent builds, approves or rejects tools.
    /// </summary>
    private static void Register(IServiceCollection services, McpTransport transport)
    {
        services.AddSingleton(provider => AgentHost.BuildToolHost(provider.GetRequiredService<AgentCatalog>(),
            provider.GetRequiredService<CoreSettings>(), provider.GetRequiredService<HostServices>()));
        var server = services.AddMcpServer().WithTools<SkillsToolProvider>()
            .WithRequestFilters(filters => filters.AddCallToolFilter(McpPrincipalFilter.For(transport)));
        if (transport == McpTransport.Http) server.WithHttpTransport();
        else server.WithStdioServerTransport();
        services.AddOptions<McpServerOptions>().PostConfigure<AgentEngine, AgentCatalog>(McpPrimitives.Add);
    }
}
