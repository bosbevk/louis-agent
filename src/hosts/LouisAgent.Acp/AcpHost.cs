using LouisAgent.Composition.Logging;
using LouisAgent.Acp.Messages;
using LouisAgent.Core.Agent.Catalog;
using LouisAgent.Core.Hosting;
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
        RunAsync(() => AgentHost.Build(catalog, services ?? HostServices.None));

    /// <summary>
    /// Runs the server on the host the builder made (F140.1): its context, built the first time it is asked for. If it
    /// fails, the reason goes to the log and the process exits with an error, as <see cref="RunAsync(AgentCatalog,
    /// HostServices?)"/> does.
    /// </summary>
    public static Task RunAcpAsync(this IHost host) =>
        RunAsync(host.Services.GetRequiredService<AgentHostContext>);

    /// <summary>Builds the host's context, runs the server on it, and logs why if either fails.</summary>
    private static async Task RunAsync(Func<AgentHostContext> build)
    {
        try
        {
            var host = build();
            await new AcpServer(host.Engine, usageInChat: host.Agent.UsageInChat).RunAsync();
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
