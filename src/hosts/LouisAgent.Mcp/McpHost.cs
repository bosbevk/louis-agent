using LouisAgent.Core.Hosting.EnvFiles;
using LouisAgent.Mcp.Config;
using LouisAgent.Mcp.Transport;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace LouisAgent.Mcp;

/// <summary>
/// Hands an MCP client the agent's tools. The client brings its own model; this publishes the tools (workspace, git,
/// DotNet*, Python*, PowerShell*, Bash*, UseSkill and the skills tools, ...) so it can call them, and the packs' feeds
/// as resources it can read.
/// </summary>
/// <remarks>
/// Composition Root: your program's entry point is the one place that wires the app, so this library never picks a pack
/// itself. Without that it would have to reference someone's project, and a package can't. The server runs on one
/// host, the program's own: over stdio .NET's console host, over HTTP a web host, and <see cref="CreateBuilder"/>
/// picks which, so a program is one builder, one <c>AddLouisAgent</c> and one run.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0074-the-folders-say-what-ships.md">ADR 0074: framework and implementation are split</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0137-a-host-composes-through-one-builder.md">ADR 0137: a host composes through one builder</seealso>
public static class McpHost
{
    /// <summary>
    /// The builder for the transport the settings name, read after the <c>.env</c> files are loaded: .NET's console
    /// host for stdio, a web host for HTTP.
    /// </summary>
    public static IHostApplicationBuilder CreateBuilder(string[] args)
    {
        HostEnvironment.Load();
        return Transport() == McpTransport.Http
            ? WebApplication.CreateBuilder(args)
            : Host.CreateApplicationBuilder(args);
    }

    /// <summary>
    /// Builds the host and serves the tools on it until the client goes: over HTTP behind the key, over stdio as the
    /// client's child process. The host is stopped and disposed when the server ends.
    /// </summary>
    public static Task RunMcpAsync(this IHostApplicationBuilder builder) =>
        RunMcpAsync(builder, host => host.RunAsync());

    /// <summary>
    /// The same, with the function that runs the built host, so a test can serve it on a test server and see what it
    /// answers.
    /// </summary>
    internal static async Task RunMcpAsync(this IHostApplicationBuilder builder, Func<IHost, Task> run)
    {
        if (builder is WebApplicationBuilder web)
        {
            web.Services.AddOptions<McpSettings>().BindConfiguration(McpSettings.Section);
            await using var app = web.Build();
            McpKeyGate.Use(app, app.Services.GetRequiredService<IOptions<McpSettings>>().Value);
            app.MapMcp();
            await run(app);
            return;
        }

        using var host = ((HostApplicationBuilder)builder).Build();
        await run(host);
    }

    /// <summary>The transport <c>MCP_TRANSPORT</c> names: unset is stdio; any other value stops start-up.</summary>
    internal static McpTransport Transport() =>
        McpTransportSetting.Parse(Environment.GetEnvironmentVariable("MCP_TRANSPORT"));
}
