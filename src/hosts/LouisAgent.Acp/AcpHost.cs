using LouisAgent.Composition.Logging;
using LouisAgent.Acp.Messages;
using LouisAgent.Core.Agent.Catalog;
using LouisAgent.Core.Hosting;
using LouisAgent.Core.Hosting.Builder;
using LouisAgent.Core.Logging;
using LouisAgent.Core.Messages;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace LouisAgent.Acp;

/// <summary>
/// The agent inside Rider's AI chat. You say which packs and identities your app has, and this speaks the protocol over
/// stdin and stdout until Rider closes it.
/// </summary>
/// <remarks>
/// Composition Root: your program's entry point is the one place that wires the app, so this library never picks a pack
/// itself. Without that it would have to reference someone's project, and a package can't.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0074-the-folders-say-what-ships.md">ADR 0074: framework and implementation are split</seealso>
public static class AcpHost
{
    /// <summary>Runs the server. If it fails, the reason goes to the log and the process exits with an error.</summary>
    public static Task RunAsync(AgentCatalog catalog, HostServices? services = null) =>
        GuardAsync(() => ServeAsync(AgentHost.Build(catalog, services ?? HostServices.None), CancellationToken.None));

    /// <summary>
    /// Runs the server on the host the builder made (F140.1): it starts the host, serves on its context, then stops
    /// and disposes the host (Louis's pick C2 of #604's review). If anything fails, starting the host among it, the
    /// reason goes to the log and the process exits with an error, as <see cref="RunAsync(AgentCatalog,
    /// HostServices?)"/> does.
    /// </summary>
    public static Task RunAcpAsync(this IHost host) => GuardAsync(() => host.RunAgentAsync(ServeAsync));

    /// <summary>
    /// Serves Rider on the host's engine until it closes the pipe, or until the host is stopping, when the server stops
    /// waiting for stdin and waits for the requests it started (FX278, FX281).
    /// </summary>
    private static Task ServeAsync(AgentHostContext host, CancellationToken stopping) =>
        new AcpServer(host.Engine, usageInChat: host.Agent.UsageInChat).RunAsync(stopping);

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
