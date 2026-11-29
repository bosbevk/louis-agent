using LouisAgent.Composition.Logging;
using LouisAgent.Composition.Messages;
using LouisAgent.Core.Agent;
using LouisAgent.Core.Agent.Catalog;
using LouisAgent.Core.Guardrails.Auth;
using LouisAgent.Core.Hosting;
using LouisAgent.Core.Logging;
using LouisAgent.Core.Messages;
using LouisAgent.Core.Messages.Holes;
using LouisAgent.Mcp.Transport;
using LouisAgent.Mcp.Messages;
using LouisAgent.Mcp.Tools;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.Server;

namespace LouisAgent.Mcp;

/// <summary>
/// Hands an MCP client the agent's tools. The client brings its own model; this publishes the tools (workspace, git,
/// DotNet*, Python*, PowerShell*, Bash*, UseSkill and the skills tools, ...) so it can call them, and the packs' feeds
/// as resources it can read (F56).
/// </summary>
/// <remarks>
/// Composition Root: your program's entry point is the one place that wires the app, so this library never picks a pack
/// itself. Without that it would have to reference someone's project, and a package can't.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0074-the-folders-say-what-ships.md">ADR 0074: framework and implementation are split</seealso>
public static class McpHost
{
    /// <summary>The settings the server's key is read from, named when a key is required and missing.</summary>
    private const string KeySettings = "MCP_API_KEY (or AGENT_API_KEY)";

    /// <summary>
    /// The same, on the host the builder made (F140.1): its catalogue and its services, and never its context, since a
    /// tool host has no model.
    /// </summary>
    /// <remarks>
    /// For now the outer host is only where the parts were composed: the MCP SDK's transport runs on a second host of
    /// its own, built in <see cref="RunAsync(string[], AgentCatalog, HostServices?)"/>, which logs to stderr by its own
    /// setting, not through core's logger. The outer host is disposed when the server finishes. Louis's pick C2 of
    /// #604's review: F140.2's register phase lets the SDK register on the program's own builder, and this second host
    /// goes then.
    /// </remarks>
    public static Task RunMcpAsync(this IHost host, string[] args) => RunMcpAsync(host, args, RunAsync);

    /// <summary>
    /// The same, with the function that serves, so a test can hold that the host's own parts are what it serves.
    /// </summary>
    internal static async Task RunMcpAsync(this IHost host, string[] args,
        Func<string[], AgentCatalog, HostServices?, Task> serve)
    {
        try
        {
            await serve(args, host.Services.GetRequiredService<AgentCatalog>(),
                host.Services.GetRequiredService<HostServices>());
        }
        finally
        {
            host.Dispose();
        }
    }

    /// <summary>Serves the tools from your catalogue, over whichever transport the settings name.</summary>
    public static async Task RunAsync(string[] args, AgentCatalog catalog, HostServices? services = null)
    {
        var engine = AgentHost.BuildToolHost(catalog, services);

        // Unset is stdio, for a client that launches this as a local subprocess (Rider, Claude Desktop). Http serves
        // Streamable HTTP instead, for a remote client (an agent built with another SDK, connecting over the network).
        // Any other value stops start-up with the names it takes.
        var transport = McpTransportSetting.Parse(Environment.GetEnvironmentVariable("MCP_TRANSPORT"));

        if (transport == McpTransport.Http)
        {
            await RunHttpAsync(args, engine, catalog);
        }
        else
        {
            await RunStdioAsync(args, engine, catalog);
        }
    }

    /// <summary>
    /// Serves the tools over stdin and stdout, for a client on this machine that starts us as its own child process.
    /// </summary>
    private static async Task RunStdioAsync(string[] args, AgentEngine engine, AgentCatalog catalog)
    {
        var builder = Host.CreateApplicationBuilder(args);

        // Log to stderr only (critical for stdio transport)
        builder.Logging.AddConsole(opts => { opts.LogToStandardErrorThreshold = LogLevel.Trace; });

        builder.Services.AddSingleton(engine);

        builder.Services
            .AddMcpServer()
            .WithStdioServerTransport()
            .WithTools<SkillsToolProvider>();

        // Publish the engine's tools (kept in sync as the agent builds, approves or rejects tools) and the packs'
        // feeds.
        builder.Services.PostConfigure<McpServerOptions>(options => McpPrimitives.Add(options, engine, catalog));

        var host = builder.Build();
        await host.RunAsync();
    }

    /// <summary>
    /// Serves the tools over the network, behind an API key, for a client somewhere else.
    /// </summary>
    private static async Task RunHttpAsync(string[] args, AgentEngine engine, AgentCatalog catalog)
    {
        var builder = WebApplication.CreateBuilder(args);

        builder.Logging.AddConsole(opts => { opts.LogToStandardErrorThreshold = LogLevel.Trace; });

        builder.Services.AddSingleton(engine);

        builder.Services
            .AddMcpServer()
            .WithHttpTransport()
            .WithTools<SkillsToolProvider>();

        builder.Services.PostConfigure<McpServerOptions>(options => McpPrimitives.Add(options, engine, catalog));

        var app = builder.Build();

        // The published tools run shell commands and write files - gate every request since this is now reachable
        // over the network instead of only a local stdio pipe. MCP_API_KEY is separate from AGENT_API_KEY (the
        // LouisAgent.Api key) so access to one can be rotated/revoked without affecting the other; it falls back to
        // AGENT_API_KEY when unset or blank (HostAuth.Key: a bare MCP_API_KEY= in an env file is no key), so a single
        // shared key still works for anyone who hasn't split them. FX18: with neither the server refuses to start,
        // before it listens, unless AGENT_AUTH=off says it is open on purpose (HostAuth, core's one rule for this and
        // the API). Over stdio no key is needed: a child process on this machine.
        string? apiKey = HostAuth.Key(Environment.GetEnvironmentVariable("MCP_API_KEY"),
            Environment.GetEnvironmentVariable("AGENT_API_KEY"));
        switch (HostAuth.AtStartup(HostAuth.Mode(Environment.GetEnvironmentVariable("AGENT_AUTH")), apiKey))
        {
            // Anything this switch doesn't know refuses to start too: the server fails closed, never open by accident.
            case HostAuthDecision.Refuse:
            default:
                var keySetting = new ApiKeyRequiredHoles(KeySettings);
                throw new InvalidOperationException(MessageText.Format(ErrorMessage.ApiKeyRequired, keySetting));
            case HostAuthDecision.StartOpen:
                AgentLogging.LoggerFactory.CreateLogger("LouisAgent.Mcp")
                    .Log(LogLevel.Warning, McpLogMessage.NoApiKey);
                break;
            // Start comes with a key: the decision says so, and the pattern lets the compiler see it.
            case HostAuthDecision.Start when apiKey is { } key:
                app.Use(async (context, next) =>
                {
                    if (HostAuth.HasKey(context.Request.Headers["x-api-key"].FirstOrDefault(),
                            context.Request.Headers.Authorization.FirstOrDefault(), key))
                    {
                        await next(context);
                        return;
                    }

                    context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                    await context.Response.WriteAsync(MessageText.Format(McpText.InvalidApiKey));
                });
                break;
        }

        app.MapMcp();
        await app.RunAsync();
    }
}
