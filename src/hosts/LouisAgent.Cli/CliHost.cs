using LouisAgent.Core.Agent.Toolsets;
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
    /// Answers the prompt you gave and stops, or opens a chat if you gave none, with every toolset the host can load.
    /// It starts the host the builder made, then stops and disposes it, even when the chat fails.
    /// </summary>
    public static Task RunCliAsync(this IHost host, string[] args) =>
        RunChatAsync(host, args, context => new ConsoleChat(context.Engine));

    /// <summary>
    /// The same chat with only the toolsets you name: an empty list is no toolset, never every one. A toolset this host
    /// doesn't know or can't use throws before anything reaches the model.
    /// </summary>
    /// <param name="host">The host the builder made.</param>
    /// <param name="args">The program's arguments; the first is the prompt to answer, when there is one.</param>
    /// <param name="toolsets">
    /// The toolsets by name; one marked with a <c>?</c> is left out when this host can't use it. Beside them the model
    /// has only the clock, and the tool that reads its identity's own skills when it has any to read on demand.
    /// </param>
    /// <param name="opening">
    /// What your program says before the first question, or on stderr for a single prompt. Its line breaks stay, and
    /// any other character that doesn't show is written as its code.
    /// </param>
    /// <exception cref="ToolsetException">A toolset is unknown, or can't be used on this host; it says why.</exception>
    public static Task RunCliAsync(this IHost host, string[] args, IReadOnlyList<string> toolsets,
        string? opening = null) =>
        RunChatAsync(host, args, context =>
            new ConsoleChat(context.Engines.GetOrCreate(toolsets)) { Opening = opening });

    /// <summary>
    /// Checks the program has its settings file, then opens the chat on the started host and runs it.
    /// </summary>
    private static Task RunChatAsync(IHost host, string[] args, Func<AgentHostContext, ConsoleChat> open)
    {
        AppSettingsFile.Require(host.Services.GetRequiredService<IHostEnvironment>());
        return host.RunAgentAsync((context, stopping) => ChatAsync(args, open(context), stopping));
    }

    /// <summary>Answers the one prompt given, or chats until the person ends it or the host is stopping.</summary>
    private static async Task ChatAsync(string[] args, ConsoleChat chat, CancellationToken stopping)
    {
        if (args.Length > 0 && !string.IsNullOrWhiteSpace(args[0]))
        {
            await chat.RunSinglePromptAsync(args[0], stopping);
            return;
        }

        await chat.RunAsync(stopping);
    }
}
