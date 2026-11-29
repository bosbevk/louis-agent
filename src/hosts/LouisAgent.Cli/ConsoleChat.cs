using LouisAgent.Cli.Messages;
using LouisAgent.Cli.Messages.Holes;
using LouisAgent.Composition.Messages;
using LouisAgent.Core.Agent;
using LouisAgent.Core.Agent.Turns;
using LouisAgent.Core.Usage.Records;
using LouisAgent.Core.Usage.Reports;
using LouisAgent.Core.Usage.Sessions;
using Microsoft.Extensions.AI;

namespace LouisAgent.Cli;

/// <summary>
/// The CLI's chat on the console: the interactive loop and single-prompt mode. It maps the engine's stream to the
/// terminal (the answer on stdout, thinking and tool status in grey, the usage line on stderr); the engine holds no
/// console code (src/docs/CLAUDE.md, Project layout, rule 4: hosts stay thin).
/// </summary>
/// <remarks>
/// It reads and writes through a <see cref="TextReader"/> and a <see cref="TextWriter"/>, the console's unless a test
/// hands its own, as <c>AcpServer</c> does, so a test can hold what it does with the host's stop (Louis's pick C3 of
/// #605's review).
/// </remarks>
/// <param name="engine">The agent it chats with.</param>
/// <param name="input">Where the user's lines come from: the console's, unless a test hands its own.</param>
/// <param name="output">Where the answer goes: the console's, unless a test hands its own.</param>
internal sealed class ConsoleChat(AgentEngine engine, TextReader? input = null, TextWriter? output = null)
{
    /// <summary>The host name the usage ledger records the CLI's requests under.</summary>
    private const string Host = "cli";

    /// <summary>What the user types to leave the chat.</summary>
    private const string ExitWord = "exit";

    /// <summary>How long a tool's status line may be before it is cut, so one call can't fill the screen.</summary>
    private const int MaxStatusChars = 160;

    private readonly TextReader _input = input ?? Console.In;
    private readonly TextWriter _output = output ?? Console.Out;

    /// <summary>
    /// Run the interactive chat loop, until the user ends it or <paramref name="stopping"/> is cancelled, which the
    /// loop notices before each prompt and a reply in progress at once (FX278). A read already waiting at the prompt
    /// can't be interrupted, so the host's grace period covers it.
    /// </summary>
    public async Task RunAsync(CancellationToken stopping = default)
    {
        var conversation = engine.StartConversation();
        // One CLI run is one session in the usage ledger.
        string session = $"{Host}_{Guid.NewGuid():N}";
        int turns = 0;
        var sessionUsage = new UsageSession(engine.Display);

        // Ctrl+C stops the reply in progress; with no reply running it exits as usual.
        CancellationTokenSource? turn = null;
        Console.CancelKeyPress += (_, e) =>
        {
            if (Volatile.Read(ref turn) is not { } active) return;
            e.Cancel = true;
            active.Cancel();
        };

        _output.WriteLine(MessageText.Format(CliUserText.Banner));
        _output.WriteLine(MessageText.Format(CliUserText.BannerHelp));
        _output.WriteLine(MessageText.Format(CliUserText.BannerCommands));

        while (!stopping.IsCancellationRequested)
        {
            _output.Write(MessageText.Format(CliUserText.YouPrompt));
            string? userInput = _input.ReadLine();

            // null = stdin closed (EOF); blank lines are ignored rather than ending the session.
            if (userInput is null || userInput.Trim().Equals(ExitWord, StringComparison.OrdinalIgnoreCase))
            {
                break;
            }

            if (string.IsNullOrWhiteSpace(userInput))
            {
                continue;
            }

            // Approval commands and /usage come from the user only; they never reach the model.
            var usedSoFar = engine.RecordsUsage ? sessionUsage.Records : null;
            if (engine.HandleUserCommand(userInput, usedSoFar, conversation) is { } commandReply)
            {
                _output.WriteLine($"\n{commandReply}\n");
                continue;
            }

            // Cancelled by Ctrl+C, or by the host stopping.
            using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(stopping);
            Volatile.Write(ref turn, cancellation);
            using var usage = UsageScope.Begin(host: Host, session: session, turn: ++turns);
            try
            {
                _output.Write(MessageText.Format(CliUserText.AssistantPrompt));
                await StreamToConsoleAsync(conversation, userInput, cancellation.Token);
                _output.WriteLine("\n");
            }
            catch (OperationCanceledException)
            {
                _output.WriteLine(MessageText.Format(CliUserText.Stopped));
            }
            catch (Exception ex)
            {
                var failure = new TurnErrorHoles(ex.Message);
                _output.WriteLine(MessageText.Format(CliUserText.TurnError, failure));
            }
            finally
            {
                Volatile.Write(ref turn, null);
                // After a stopped or failed reply too: what its requests used was still charged.
                WriteUsageLine(sessionUsage.EndTurn(usage.Records));
            }
        }
    }

    /// <summary>
    /// Run a single prompt and exit (non-interactive mode). The host stopping cancels it, and that is a normal end, so
    /// the host still stops and is disposed (FX278); any other failure exits with an error.
    /// </summary>
    public async Task RunSinglePromptAsync(string userInput, CancellationToken stopping = default)
    {
        using var usage = UsageScope.Begin(host: Host, session: $"{Host}_{Guid.NewGuid():N}", turn: 1);
        try
        {
            await StreamToConsoleAsync(engine.StartConversation(), userInput, stopping);
            _output.WriteLine();
            // One prompt is the whole session, so the line has no session total.
            if (usage.Records.Count > 0) WriteUsageLine(UsageText.Line(usage.Records, display: engine.Display));
        }
        catch (OperationCanceledException) when (stopping.IsCancellationRequested)
        {
            // Stopped by the host: said, and left to the host to stop and dispose, never Environment.Exit.
            _output.WriteLine(MessageText.Format(CliUserText.Stopped));
        }
        catch (Exception ex)
        {
            var failure = new PromptErrorHoles(ex.Message);
            _output.WriteLine(MessageText.Format(CliUserText.PromptError, failure));
            Environment.Exit(1);
        }
    }

    /// <summary>
    /// The usage line, in grey on stderr: stdout stays the answer alone, so a script reading a single prompt's answer
    /// isn't given usage text.
    /// </summary>
    private static void WriteUsageLine(string? line)
    {
        if (line is null) return;
        var previous = Console.ForegroundColor;
        Console.ForegroundColor = ConsoleColor.DarkGray;
        Console.Error.WriteLine(line);
        Console.Error.WriteLine();
        Console.ForegroundColor = previous;
    }

    /// <summary>Writes the reply as it streams (thinking in grey), with a one-line status for each tool call.</summary>
    private async Task StreamToConsoleAsync(Conversation conversation, string userInput,
        CancellationToken cancellationToken = default)
    {
        bool midLine = false, inThinking = false;
        // Every piece of every update, in the order they came, as one stream.
        var contents = engine.StreamPromptAsync(conversation, userInput, cancellationToken)
            .SelectMany(update => update.Contents);
        await foreach (var content in contents)
        {
            switch (content)
            {
                case TextReasoningContent { Text.Length: > 0 } thinking:
                    var previous = Console.ForegroundColor;
                    Console.ForegroundColor = ConsoleColor.DarkGray;
                    _output.Write(thinking.Text);
                    Console.ForegroundColor = previous;
                    midLine = !thinking.Text.EndsWith('\n');
                    inThinking = true;
                    break;
                case TextContent { Text.Length: > 0 } text:
                    // Separates the thinking from the answer that follows it.
                    if (inThinking) _output.Write(midLine ? "\n\n" : "\n");
                    inThinking = false;
                    _output.Write(text.Text);
                    midLine = !text.Text.EndsWith('\n');
                    break;
                case FunctionCallContent call:
                    if (midLine) _output.WriteLine();
                    inThinking = false;
                    var asked = new ToolCallStatusHoles(call.Name, ToolCallText.Describe(call.Arguments));
                    WriteStatus(MessageText.Format(CliUserText.ToolCallStatus, asked));
                    midLine = false;
                    break;
                case FunctionResultContent result:
                    var outcome = result.Exception is null ? CliUserText.ToolDone : CliUserText.ToolFailed;
                    var ended = new ToolResultStatusHoles(MessageText.Format(outcome),
                        FirstLine(result.Result?.ToString()));
                    WriteStatus(MessageText.Format(CliUserText.ToolResultStatus, ended));
                    break;
            }
        }

        // The first line of a tool's answer, trimmed; nothing when it gave none.
        static string FirstLine(string? text) => (text ?? string.Empty).Split('\n', 2)[0].Trim();
    }

    /// <summary>A status line in grey, cut short when it runs long.</summary>
    private void WriteStatus(string line)
    {
        var previous = Console.ForegroundColor;
        Console.ForegroundColor = ConsoleColor.DarkGray;
        _output.WriteLine(line.Length > MaxStatusChars ? $"{line[..MaxStatusChars]}..." : line);
        Console.ForegroundColor = previous;
    }
}
