using LouisAgent.Core.Config;
using LouisAgent.Core.Hosting.Builder.ProgramFiles;
using LouisAgent.Mcp.Config;
using LouisAgent.Mcp.Transport;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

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
    /// The builder for the transport <c>Mcp:Transport</c> names, read ahead: .NET's console host for stdio, a web host
    /// for HTTP. The choice is kept on its services for the MCP server.
    /// </summary>
    public static IHostApplicationBuilder CreateBuilder(string[] args)
    {
        var transport = McpTransportSetting.From(args);
        IHostApplicationBuilder builder = transport == McpTransport.Http
            ? WebApplication.CreateBuilder(args)
            : Host.CreateApplicationBuilder(args);
        builder.Services.AddSingleton(new ChosenTransport(transport));
        return builder;
    }

    /// <summary>
    /// Builds the host and serves the tools on it until the client goes: over HTTP behind the origin check and the
    /// key, over stdio as the client's child process. The host is stopped and disposed when the server ends.
    /// </summary>
    public static Task RunMcpAsync(this IHostApplicationBuilder builder)
    {
        AppSettingsFile.Require(builder.Environment);
        return RunMcpAsync(builder, host => host.RunAsync());
    }

    /// <summary>
    /// The same, with the function that runs the built host, so a test can serve it on a test server and see what it
    /// answers.
    /// </summary>
    internal static async Task RunMcpAsync(this IHostApplicationBuilder builder, Func<IHost, Task> run)
    {
        if (builder is WebApplicationBuilder web)
        {
            await using var app = web.Build();
            bool lastingHashKey = app.Services.GetRequiredService<AgentOptions>().AuditHashKey is not null;
            // The origin comes before the key: another site's page is turned away even when it brings the key.
            McpOriginGate.Use(app);
            McpKeyGate.Use(app, app.Services.GetRequiredService<McpSettings>(), lastingHashKey);
            app.MapMcp();
            await run(app);
            return;
        }

        using var host = ((HostApplicationBuilder)builder).Build();
        await run(host);
    }
}
