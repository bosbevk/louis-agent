using LouisAgent.Core.Config.Settings;
using LouisAgent.Core.Hosting.Builder;
using LouisAgent.Core.Mcp.Config;
using LouisAgent.Core.Mcp.Config.Credentials;
using LouisAgent.Core.Mcp.Credentials;
using LouisAgent.Core.Mcp.Listing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace LouisAgent.Core.Mcp;

/// <summary>
/// Other MCP servers as a part of the host: <c>agent.AddMcpServers()</c> gives its agents the tools of each server the
/// <c>McpServers</c> section names, as a toolset under the server's name.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0137-a-host-composes-through-one-builder.md">ADR 0137: a host composes through one builder</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0139-a-hosts-settings-are-options-appsettings-their-defaults.md">ADR 0139: a host's settings are options, appsettings their defaults</seealso>
public static class McpServersPart
{
    /// <summary>
    /// Adds the servers the settings name, asked for their tools before the host's first chat and for as long as it
    /// runs. Settings that can't be right stop the program here, naming each key.
    /// </summary>
    public static LouisAgentBuilder AddMcpServers(this LouisAgentBuilder agent)
    {
        // Bound for the host, and read now as well, since the catalogue needs the names as the host is composed.
        Bind(agent.Services);
        (McpServersOptions servers, McpServerLimits limits) = Read(agent.Configuration);

        var pack = new McpServersPack(servers);
        agent.AddPack(pack);
        agent.Services.TryAddSingleton(TimeProvider.System);

        // Checked as the host starts, once its catalogue exists, and so before any server is asked.
        agent.Services.AddSingleton<IValidateOptions<McpServersOptions>, McpServerSkillChecks>();
        agent.Services.AddSingleton<IValidateOptions<McpServersOptions>, ServerTokenChecks>();
        agent.Services.AddHostedService(provider => Watch(pack, servers, limits, provider));
        return agent;
    }

    /// <summary>The servers' section and their limits', each bound and checked as every part's is.</summary>
    private static void Bind(IServiceCollection services)
    {
        SettingsSection.Bind<McpServerLimits>(services, McpServerLimits.Section);
        SettingsSection.Bind<McpServersOptions, McpServersChecks>(services, McpServersOptions.Section);
    }

    /// <summary>Both sections from this configuration, through the very binding the host makes.</summary>
    private static (McpServersOptions Servers, McpServerLimits Limits) Read(IConfiguration configuration)
    {
        var services = new ServiceCollection();
        services.AddSingleton(configuration);
        Bind(services);
        using ServiceProvider provider = services.BuildServiceProvider();
        return (provider.GetRequiredService<McpServersOptions>(), provider.GetRequiredService<McpServerLimits>());
    }

    /// <summary>
    /// What asks the servers, made as the host starts with the host's own limits, clock and log, the product's source
    /// of tokens if it registered one, and the slots it fills handed to the pack.
    /// </summary>
    private static ServerWatch Watch(McpServersPack pack, McpServersOptions servers, McpServerLimits limits,
        IServiceProvider provider)
    {
        var watch = new ServerWatch(servers, provider.GetService<IServerTokens>(), limits,
            provider.GetRequiredService<CoreSettings>().Limits.Turns, provider.GetRequiredService<TimeProvider>(),
            provider.GetRequiredService<ILogger<ServerWatch>>());
        pack.Serve(watch.Slots);
        return watch;
    }
}
