using LouisAgent.Cli.Lines;
using LouisAgent.Cli.Looks;
using LouisAgent.Cli.Screens;
using LouisAgent.Cli.Screens.Rich.Typing;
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
    /// Every line you type, an answer to a question about a call too, is read through <see cref="Console.In"/> as it is
    /// when you call this, so a reader of your own, put there with <see cref="Console.SetIn"/> first, gets each one.
    /// </summary>
    /// <param name="host">
    /// The host the builder made. This starts it, then stops and disposes it, even when the chat fails.
    /// </param>
    /// <param name="args">The program's arguments; the first is the prompt to answer, when there is one.</param>
    public static Task RunCliAsync(this IHost host, string[] args) =>
        RunOnTerminalAsync(host, args, TerminalFacts.Read(FindPrompt(args) is null),
            (context, screen, input) => new ConsoleChat(context.Engine, screen, input));

    /// <summary>
    /// The same chat with only the toolsets you name. Every line you type, an answer to a question about a call too, is
    /// read through <see cref="Console.In"/> as it is when you call this, so a reader of your own, put there with
    /// <see cref="Console.SetIn"/> first, gets each one.
    /// </summary>
    /// <param name="host">
    /// The host the builder made. This starts it, then stops and disposes it, even when the chat fails.
    /// </param>
    /// <param name="args">The program's arguments; the first is the prompt to answer, when there is one.</param>
    /// <param name="toolsets">
    /// The toolsets by name: an empty list is no toolset, never every one, and one marked with a <c>?</c> is left out
    /// when this host can't use it. Beside them the model has only the clock, and the tool that reads its identity's
    /// own skills when it has any to read on demand.
    /// </param>
    /// <param name="opening">
    /// What your program says before the first question, or on stderr for a single prompt. Its line breaks stay, and
    /// any other character that doesn't show is written as its code.
    /// </param>
    /// <param name="look">
    /// What a chat opens with: a card that says who your program is, and a table of what is working. A single prompt
    /// shows none of it, and without one the chat opens as louis-agent.
    /// </param>
    /// <exception cref="ToolsetException">
    /// A toolset is unknown, or can't be used on this host; it says why, before anything reaches the model.
    /// </exception>
    public static Task RunCliAsync(this IHost host, string[] args, IReadOnlyList<string> toolsets,
        string? opening = null, CliLook? look = null) =>
        RunCliAsync(host, args, toolsets, opening, look, TerminalFacts.Read(FindPrompt(args) is null));

    /// <summary>The same on a terminal of which these are the facts.</summary>
    internal static Task RunCliAsync(IHost host, string[] args, IReadOnlyList<string> toolsets, string? opening,
        CliLook? look, TerminalFacts facts) =>
        RunOnTerminalAsync(host, args, facts, (context, screen, input) =>
            new ConsoleChat(context.Engines.GetOrCreate(toolsets), screen, input)
            {
                Opening = opening,
                Look = look ?? new CliLook()
            });

    /// <summary>
    /// Checks the program has its settings file, then opens the chat on the started host and runs it. The terminal is
    /// put back however it ends.
    /// </summary>
    private static async Task RunOnTerminalAsync(IHost host, string[] args, TerminalFacts facts,
        Func<AgentHostContext, IChatScreen, TextReader, ConsoleChat> open)
    {
        AppSettingsFile.Require(host.Services.GetRequiredService<IHostEnvironment>());

        // The program's own reader is taken before a screen sets anything on the console, and it is the only one.
        var input = Console.In;
        using var screen = ChatScreens.Open(facts, host.Services.GetService<KeyboardLines>(),
            host.Services.GetService<ChatLines>());
        await host.RunAgentAsync((context, stopping) =>
            ChatAsync(FindPrompt(args), open(context, screen, input), stopping));
    }

    /// <summary>Answers the one prompt given, or chats until the person ends it or the host is stopping.</summary>
    private static Task ChatAsync(string? prompt, ConsoleChat chat, CancellationToken stopping) =>
        prompt is null ? chat.RunAsync(stopping) : chat.RunSinglePromptAsync(prompt, stopping);

    /// <summary>The prompt on the program's command line; none when it is blank or isn't there.</summary>
    private static string? FindPrompt(string[] args) =>
        args.Length > 0 && !string.IsNullOrWhiteSpace(args[0]) ? args[0] : null;
}
