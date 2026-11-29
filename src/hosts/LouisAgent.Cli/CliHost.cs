using LouisAgent.Core.Agent.Catalog;
using LouisAgent.Core.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace LouisAgent.Cli;

/// <summary>
/// A chat with the agent in your terminal. You say which packs and identities your app has, and this does the rest.
/// </summary>
/// <remarks>
/// Composition Root: your program's entry point is the one place that wires the app, so this library never picks a pack
/// itself. Without that it would have to reference someone's project, and a package can't. The program names its
/// parts with the builder and runs the host it made (<see cref="RunCliAsync"/>, F140.1); <see cref="RunAsync"/>
/// stays as the way to hand the parts over by hand.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0074-the-folders-say-what-ships.md">ADR 0074: framework and implementation are split</seealso>
public static class CliHost
{
    /// <summary>Answers the prompt you gave and stops, or opens a chat if you gave none.</summary>
    public static Task RunAsync(string[] args, AgentCatalog catalog, HostServices? services = null) =>
        ChatAsync(args, AgentHost.Build(catalog, services ?? HostServices.None));

    /// <summary>The same, on the host the builder made: its context, built the first time it is asked for.</summary>
    public static Task RunCliAsync(this IHost host, string[] args) =>
        ChatAsync(args, host.Services.GetRequiredService<AgentHostContext>());

    /// <summary>Answers the one prompt given, or opens a chat on the host's engine.</summary>
    private static async Task ChatAsync(string[] args, AgentHostContext host)
    {
        var chat = new ConsoleChat(host.Engine);

        if (args.Length > 0 && !string.IsNullOrWhiteSpace(args[0]))
        {
            await chat.RunSinglePromptAsync(args[0]);
            return;
        }

        await chat.RunAsync();
    }
}
