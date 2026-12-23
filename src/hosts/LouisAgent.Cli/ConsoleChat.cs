using LouisAgent.Abstractions.Messages;
using LouisAgent.Abstractions.Sessions;
using LouisAgent.Cli.Messages;
using LouisAgent.Cli.Messages.Holes;
using LouisAgent.Cli.Text;
using LouisAgent.Core.Agent;
using LouisAgent.Core.Agent.Turns;
using LouisAgent.Core.Usage.Records;
using LouisAgent.Core.Usage.Reports;
using LouisAgent.Core.Usage.Sessions;
using Microsoft.Extensions.AI;

namespace LouisAgent.Cli;

/// <summary>
/// The CLI's chat on the console: the interactive loop and single-prompt mode. It maps the engine's stream to the
/// terminal (the answer on stdout, the thinking and tool status there too, in grey, and the usage line on stderr), and
/// puts a call the host's policy asks about to the person; the engine holds no console code, as hosts stay thin.
/// </summary>
/// <remarks>
/// It reads and writes through a <see cref="TextReader"/> and a <see cref="TextWriter"/>, the console's unless a test
/// hands its own, as <c>AcpServer</c> does, so a test can hold what it does with the host's stop and with a call put to
/// the person.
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

    /// <summary>Where the person's lines come from.</summary>
    private readonly TextReader _input = input ?? Console.In;

    /// <summary>
    /// Where everything the chat prints goes, as text alone, so nothing a model or a tool wrote can drive the terminal.
    /// </summary>
    private readonly PlainTextWriter _output = new(output ?? Console.Out);

    /// <summary>What the program says before the first question; nothing when it is blank.</summary>
    public string? Opening { get; init; }

    /// <summary>Puts a call waiting on the person to them, on the same lines as the chat.</summary>
    private ConsoleAsk Asker => field ??= new ConsoleAsk(_input, _output);

    /// <summary>What stops the reply in progress; none between replies.</summary>
    private CancellationTokenSource? _reply;

    /// <summary>Stops the reply in progress, as Ctrl+C does, if there is one.</summary>
    internal bool TryStopReply()
    {
        if (Volatile.Read(ref _reply) is not { } active) return false;
        active.Cancel();
        return true;
    }

    /// <summary>
    /// Run the interactive chat loop for the person at this machine, until they end it or <paramref name="stopping"/>
    /// is cancelled, which the loop notices before each prompt and a reply in progress at once. A read already waiting
    /// at the prompt can't be interrupted, so the host's grace period covers it.
    /// </summary>
    public async Task RunAsync(CancellationToken stopping = default)
    {
        // Every turn and every answer typed here is the person's at this machine.
        using var principal = TurnPrincipal.Use(TurnPrincipal.ForThisMachine());
        var conversation = engine.StartConversation();
        // One CLI run is one session in the usage ledger.
        string session = $"{Host}_{Guid.NewGuid():N}";
        int turns = 0;
        var sessionUsage = new UsageSession(engine.Display);

        // Ctrl+C stops the reply in progress; with no reply running it exits as usual.
        Console.CancelKeyPress += (_, e) =>
        {
            if (TryStopReply()) e.Cancel = true;
        };

        _output.WriteLine(MessageText.Format(CliUserText.Banner));
        _output.WriteLine(MessageText.Format(CliUserText.BannerHelp));
        _output.WriteLine(MessageText.Format(CliUserText.BannerCommands));
        WriteOpening(_output);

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
            if (await engine.HandleUserCommandAsync(userInput, usedSoFar, conversation, stopping) is { } commandReply)
            {
                _output.WriteLine($"\n{commandReply}\n");
                continue;
            }

            // Cancelled by Ctrl+C, or by the host stopping.
            using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(stopping);
            Volatile.Write(ref _reply, cancellation);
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
                Volatile.Write(ref _reply, null);
                // After a stopped or failed reply too: what its requests used was still charged.
                WriteUsageLine(sessionUsage.EndTurn(usage.Records));
            }
        }
    }

    /// <summary>
    /// Run a single prompt for the person at this machine and exit (non-interactive mode), a script's run too. The
    /// host stopping cancels it, a normal end, so the host still stops and is disposed; any other failure exits.
    /// </summary>
    public async Task RunSinglePromptAsync(string userInput, CancellationToken stopping = default)
    {
        using var principal = TurnPrincipal.Use(TurnPrincipal.ForThisMachine());
        using var usage = UsageScope.Begin(host: Host, session: $"{Host}_{Guid.NewGuid():N}", turn: 1);
        // On stderr, so a script reading the reply from stdout isn't given the program's own words.
        WriteOpening(Console.Error);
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
    /// The program's opening with a blank line after it. It may hold a value read from elsewhere, so nothing in it
    /// is hidden.
    /// </summary>
    private void WriteOpening(TextWriter writer)
    {
        if (string.IsNullOrWhiteSpace(Opening)) return;
        foreach (string line in VisibleText.EscapeLines(Opening.TrimEnd())) writer.WriteLine(line);
        writer.WriteLine();
    }

    /// <summary>
    /// The usage line, in grey on stderr, so a script reading a single prompt's reply from stdout isn't given usage
    /// text.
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

    /// <summary>
    /// Writes the reply as it streams. A reply that ends waiting on calls puts each to the person, and only once every
    /// one has its answer keeps them and writes the reply they send the same way.
    /// </summary>
    private async Task StreamToConsoleAsync(Conversation conversation, string userInput,
        CancellationToken cancellationToken = default)
    {
        var turn = engine.StreamPromptAsync(conversation, userInput, cancellationToken);
        while (true)
        {
            var asked = await WriteTurnAsync(turn);
            if (asked.Count == 0) return;
            // With an answer missing nothing is kept, so the engine drops the whole set at the person's next message.
            if (Asker.AskEach(asked, cancellationToken) is not { } answers) return;

            foreach (var (request, answer) in asked.Zip(answers))
                engine.AnswerApproval(conversation, request.RequestId, answer);
            if (!conversation.ApprovalsAnswered) return;
            turn = engine.StreamAnswersAsync(conversation, cancellationToken);
        }
    }

    /// <summary>
    /// Writes one turn as it streams (thinking in grey), with a one-line status for each tool call, and gives back
    /// the calls it ended waiting on.
    /// </summary>
    private async Task<List<ToolApprovalRequestContent>> WriteTurnAsync(IAsyncEnumerable<ChatResponseUpdate> turn)
    {
        var asked = new List<ToolApprovalRequestContent>();
        bool midLine = false, inThinking = false;
        // Every piece of every update, in the order they came, as one stream.
        await foreach (var content in turn.SelectMany(update => update.Contents))
        {
            switch (content)
            {
                case ToolApprovalRequestContent request:
                    asked.Add(request);
                    break;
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
                    var called = new ToolCallStatusHoles(call.Name, ToolCallText.Describe(call.Arguments));
                    WriteStatus(MessageText.Format(CliUserText.ToolCallStatus, called));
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

        // The question never shares a line with what the model wrote, before the call or after it.
        if (asked.Count > 0 && midLine) _output.WriteLine();
        return asked;

        // The first line of a tool's answer, trimmed; nothing when it gave none.
        static string FirstLine(string? text) => (text ?? string.Empty).Split('\n', 2)[0].Trim();
    }

    /// <summary>A status in grey, on one line whatever it holds, cut short when it runs long.</summary>
    private void WriteStatus(string status)
    {
        var previous = Console.ForegroundColor;
        Console.ForegroundColor = ConsoleColor.DarkGray;
        string line = PlainTextWriter.EscapeToOneLine(status);
        _output.WriteLine(line.Length > MaxStatusChars ? $"{line[..MaxStatusChars]}..." : line);
        Console.ForegroundColor = previous;
    }
}
