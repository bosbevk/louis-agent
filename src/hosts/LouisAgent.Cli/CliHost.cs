using LouisAgent.Core.Hosting;
using LouisAgent.Core.Hosting.Builder;
using LouisAgent.Core.Hosting.Builder.ProgramFiles;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace LouisAgent.Cli;

/// <summary>
/// A chat with the agent in your terminal. Your program names its parts and its catalogue on the builder, and this
/// runs the host it made.
/// </summary>
/// <remarks>
/// Composition Root: your program's entry point is the one place that wires the app, so this library never picks a pack
/// itself. Without that it would have to reference someone's project, and a package can't.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0074-the-folders-say-what-ships.md">ADR 0074: framework and implementation are split</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0137-a-host-composes-through-one-builder.md">ADR 0137: a host composes through one builder</seealso>
public static class CliHost
{
    /// <summary>
    /// Answers the prompt you gave and stops, or opens a chat if you gave none, on the host the builder made: it
    /// starts the host, chats on its context, then stops and disposes the host, even when the chat fails.
    /// </summary>
    public static Task RunCliAsync(this IHost host, string[] args)
    {
        AppSettingsFile.Require(host.Services.GetRequiredService<IHostEnvironment>());
        return host.RunAgentAsync((context, stopping) => ChatAsync(args, context, stopping));
    }

    /// <summary>
    /// Answers the one prompt given, or opens a chat on the host's engine, until the host is stopping.
    /// </summary>
    private static async Task ChatAsync(string[] args, AgentHostContext host, CancellationToken stopping)
    {
        var chat = new ConsoleChat(host.Engine);
        if (args.Length > 0 && !string.IsNullOrWhiteSpace(args[0]))
        {
            await chat.RunSinglePromptAsync(args[0], stopping);
            return;
        }

        await chat.RunAsync(stopping);
    }
}
