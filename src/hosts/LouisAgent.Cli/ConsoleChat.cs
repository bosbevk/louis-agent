using LouisAgent.Abstractions.Messages;
using LouisAgent.Abstractions.Sessions;
using LouisAgent.Cli.Looks;
using LouisAgent.Cli.Messages;
using LouisAgent.Cli.Messages.Holes;
using LouisAgent.Cli.Replies;
using LouisAgent.Cli.Screens;
using LouisAgent.Cli.Screens.Plain;
using LouisAgent.Core.Agent;
using LouisAgent.Core.Agent.Turns;
using LouisAgent.Core.Usage.Records;
using LouisAgent.Core.Usage.Reports;
using LouisAgent.Core.Usage.Sessions;
using Microsoft.Extensions.AI;

namespace LouisAgent.Cli;

/// <summary>
/// The CLI's chat: the interactive loop and single-prompt mode, with a call the host's policy asks about put to the
/// person. It decides what happens and tells a screen to show it.
/// </summary>
/// <param name="engine">The agent it chats with.</param>
/// <param name="screen">What shows the chat.</param>
/// <param name="input">Where the user's lines come from: the console's, unless a test hands its own.</param>
internal sealed class ConsoleChat(AgentEngine engine, IChatScreen screen, TextReader? input = null)
{
    /// <summary>A chat on a plain screen, writing to the given writer or the console's.</summary>
    public ConsoleChat(AgentEngine engine, TextReader? input = null, TextWriter? output = null)
        : this(engine, new PlainScreen(output), input)
    {
    }

    /// <summary>The host name the usage ledger records the CLI's requests under.</summary>
    private const string Host = "cli";

    /// <summary>What the user types to leave the chat.</summary>
    private const string ExitWord = "exit";

    /// <summary>Where the person's lines come from.</summary>
    private readonly TextReader _input = input ?? Console.In;

    /// <summary>What the program says before the first question; nothing when it is blank.</summary>
    public string? Opening { get; init; }

    /// <summary>What the chat opens with; a single prompt shows none of it.</summary>
    public CliLook Look { get; init; } = new();

    /// <summary>Puts a call waiting on the person to them, on the same screen as the chat.</summary>
    private ConsoleAsk Asker => field ??= new ConsoleAsk(_input, screen);

    /// <summary>What became of each call, kept across replies, since a stop carries some into the next one.</summary>
    private readonly CallStates _calls = new();

    /// <summary>What stops the reply in progress; none between replies.</summary>
    private CancellationTokenSource? _reply;

    /// <summary>The person left with Ctrl+C, so a line that still comes in is no message.</summary>
    private volatile bool _isLeft;

    /// <summary>Stops the reply in progress, as Ctrl+C does, if there is one.</summary>
    internal bool TryStopReply()
    {
        if (Volatile.Read(ref _reply) is not { } active) return false;
        active.Cancel();
        return true;
    }

    /// <summary>
    /// Stops the reply in progress and lets the program go on. With none in progress the program ends, and nothing
    /// after the chat runs any more, so the screen gives the terminal back here.
    /// </summary>
    internal bool OnCtrlC()
    {
        if (TryStopReply()) return true;
        _isLeft = true;
        screen.Dispose();
        return false;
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
            if (OnCtrlC()) e.Cancel = true;
        };

        screen.ShowWelcome(Look, Opening);

        while (!stopping.IsCancellationRequested)
        {
            screen.AskForMessage();
            string? userInput = _input.ReadLine();
            if (_isLeft) break;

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
                screen.ShowNotice(ChatNotice.CommandReply, commandReply);
                continue;
            }

            // Cancelled by Ctrl+C, or by the host stopping.
            using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(stopping);
            Volatile.Write(ref _reply, cancellation);
            using var usage = UsageScope.Begin(host: Host, session: session, turn: ++turns);
            try
            {
                screen.StartReply();
                await StreamToConsoleAsync(conversation, userInput, cancellation.Token);
                screen.EndReply();
            }
            catch (OperationCanceledException)
            {
                screen.ShowNotice(ChatNotice.Stopped, MessageText.Format(CliUserText.Stopped));
            }
            catch (Exception ex)
            {
                var failure = new TurnErrorHoles(ex.Message);
                screen.ShowNotice(ChatNotice.Failed, MessageText.Format(CliUserText.TurnError, failure));
            }
            finally
            {
                Volatile.Write(ref _reply, null);
                // After a stopped or failed reply too: what its requests used was still charged.
                if (sessionUsage.EndTurn(usage.Records) is { } line) screen.ShowUsage(line);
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
        // Apart from the reply, so a script reading it isn't given the program's own words.
        screen.ShowPromptOpening(Opening);
        try
        {
            await StreamToConsoleAsync(engine.StartConversation(), userInput, stopping);
            screen.BreakLine();
            // One prompt is the whole session, so the line has no session total.
            if (usage.Records.Count > 0) screen.ShowUsage(UsageText.Line(usage.Records, display: engine.Display));
        }
        catch (OperationCanceledException) when (stopping.IsCancellationRequested)
        {
            // Stopped by the host: said, and left to the host to stop and dispose, never Environment.Exit.
            screen.ShowNotice(ChatNotice.Stopped, MessageText.Format(CliUserText.Stopped));
        }
        catch (Exception ex)
        {
            var failure = new PromptErrorHoles(ex.Message);
            screen.ShowNotice(ChatNotice.Failed, MessageText.Format(CliUserText.PromptError, failure));
            Environment.Exit(1);
        }
    }

    /// <summary>
    /// Shows the reply as it streams. A reply that ends waiting on calls puts each to the person, and only once every
    /// one has its answer keeps them and shows the reply they send the same way.
    /// </summary>
    private async Task StreamToConsoleAsync(Conversation conversation, string userInput,
        CancellationToken cancellationToken = default)
    {
        var printer = new TurnPrinter(screen, _calls);
        var turn = engine.StreamPromptAsync(conversation, userInput, cancellationToken);
        while (true)
        {
            var asked = await printer.PrintAsync(turn);
            if (asked.Count == 0) return;
            // None of them runs until each has its answer, so a stop or a closed input from here leaves them so marked.
            _calls.MarkNotRun(asked);
            // With an answer missing nothing is kept, so the engine drops the whole set at the person's next message.
            if (Asker.AskEach(asked, cancellationToken) is not { } answers) return;

            foreach (var (request, answer) in asked.Zip(answers))
                engine.AnswerApproval(conversation, request.RequestId, answer);
            if (!conversation.ApprovalsAnswered) return;
            _calls.MarkAnswered(asked, answers);
            turn = engine.StreamAnswersAsync(conversation, cancellationToken);
        }
    }
}
