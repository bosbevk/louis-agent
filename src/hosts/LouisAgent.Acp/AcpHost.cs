using LouisAgent.Abstractions.Logging;
using LouisAgent.Acp.Config;
using LouisAgent.Acp.Messages;
using LouisAgent.Core.Hosting;
using LouisAgent.Core.Hosting.Builder;
using LouisAgent.Core.Hosting.Builder.ProgramFiles;
using LouisAgent.Core.Logging;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace LouisAgent.Acp;

/// <summary>
/// The agent inside Rider's AI chat. Your program names its parts and its catalogue on the builder, and this speaks
/// the protocol over stdin and stdout on the host it made until Rider closes it.
/// </summary>
/// <remarks>
/// Composition Root: your program's entry point is the one place that wires the app, so this library never picks a pack
/// itself. Without that it would have to reference someone's project, and a package can't.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0074-the-folders-say-what-ships.md">ADR 0074: framework and implementation are split</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0137-a-host-composes-through-one-builder.md">ADR 0137: a host composes through one builder</seealso>
public static class AcpHost
{
    /// <summary>
    /// Runs the server on the host the builder made, with the ACP limits its <c>.Acp()</c> part bound: it starts the
    /// host, serves on its context, then stops and disposes it. If anything fails, a limit out of range among it, the
    /// reason goes to the log and the process exits with an error.
    /// </summary>
    public static Task RunAcpAsync(this IHost host) => GuardAsync(() =>
    {
        AppSettingsFile.Require(host.Services.GetRequiredService<IHostEnvironment>());
        var limits = host.Services.GetRequiredService<AcpLimits>();
        var settings = host.Services.GetRequiredService<AcpSettings>();
        return host.RunAgentAsync((context, stopping) => ServeAsync(context, limits, settings, stopping));
    });

    /// <summary>
    /// Serves Rider on the host's engine until it closes the pipe, or until the host is stopping, when the server stops
    /// waiting for stdin and waits for the requests it started.
    /// </summary>
    private static Task ServeAsync(AgentHostContext host, AcpLimits limits, AcpSettings settings,
        CancellationToken stopping) =>
        new AcpServer(host.Engine, limits, usageInChat: host.Agent.UsageInChat, settings: settings)
            .RunAsync(stopping);

    /// <summary>Runs the server, and logs why if it fails.</summary>
    private static async Task GuardAsync(Func<Task> serve)
    {
        try
        {
            await serve();
        }
        catch (Exception ex)
        {
            // Stdout is the protocol, so the only place a reason can go is the log on stderr.
            AgentLogging.LoggerFactory.CreateLogger("LouisAgent.Acp")
                .Log(LogLevel.Error, AcpLogMessage.ServerStopped, exception: ex, tag: "ACP");
            Environment.ExitCode = 1;
        }
    }
}
