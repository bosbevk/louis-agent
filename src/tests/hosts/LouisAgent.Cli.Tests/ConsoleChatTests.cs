using System.Runtime.CompilerServices;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Abstractions.Sessions;
using LouisAgent.Cli.Messages;
using LouisAgent.Cli.Screens;
using LouisAgent.Cli.Screens.Plain;
using LouisAgent.Cli.Screens.Rich;
using LouisAgent.Cli.Tests.Paying;
using LouisAgent.Cli.Tests.Terminal;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Agent;
using LouisAgent.Core.Agent.Approvals;
using LouisAgent.Core.Agent.Tools;
using LouisAgent.Core.Prompting.Providers;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Time.Testing;

namespace LouisAgent.Cli.Tests;

/// <summary>
/// The CLI's chat honours the host's stop: it ends before its next prompt, and a single prompt the stop cancels ends
/// cleanly, so the host still stops and is disposed. A typed command is answered without the model.
/// </summary>
public class ConsoleChatTests
{
    /// <summary>What the model answers when it is let finish: a word no banner or prompt of the chat holds.</summary>
    private const string Answer = "Melktert";

    /// <summary>A chat whose host is already stopping ends before its first prompt, reading nothing.</summary>
    [Test]
    public async Task AChatOnAStoppingHost_EndsBeforeItsPrompt()
    {
        var input = new StringReader("hello\n");
        var output = new StringWriter();

        await new ConsoleChat(Engine(), input, output).RunAsync(new CancellationToken(canceled: true));

        Assert.Multiple(() =>
        {
            Assert.That(output.ToString(), Does.Not.Contain(MessageText.Format(CliUserText.YouPrompt)));
            Assert.That(input.ReadLine(), Is.EqualTo("hello"), "the line was never read");
        });
    }

    /// <summary>A stop between turns ends the chat before it reads the next line.</summary>
    [Test]
    public async Task AStopBetweenTurns_EndsTheChat_BeforeTheNextLine()
    {
        using var stopping = new CancellationTokenSource();
        var input = new StopAfterFirstLine(stopping, "   ", "never read");

        await new ConsoleChat(Engine(), input, new StringWriter()).RunAsync(stopping.Token);

        Assert.That(input.LinesRead, Is.EqualTo(1));
    }

    /// <summary>
    /// A reply the stop catches is cancelled with it: the reply's own token is joined to the host's, so the model
    /// stops, the chat says so, and the loop ends.
    /// </summary>
    [Test]
    public async Task AReplyTheStopCatches_IsCancelled_SaidAsStopped()
    {
        using var stopping = new CancellationTokenSource();
        var output = new StringWriter();
        var input = new StopAfterFirstLine(stopping, "hello", "never read");

        await new ConsoleChat(Engine(), input, output).RunAsync(stopping.Token);

        Assert.Multiple(() =>
        {
            Assert.That(output.ToString(), Does.Contain(MessageText.Format(CliUserText.Stopped)));
            Assert.That(output.ToString(), Does.Not.Contain(Answer), "the model never answered");
            Assert.That(input.LinesRead, Is.EqualTo(1));
        });
    }

    /// <summary>
    /// A single prompt the host's stop cancels ends cleanly, said as stopped: it never reaches the error path, which
    /// ends the process before the host can stop.
    /// </summary>
    [Test]
    public async Task ASinglePromptTheStopCancels_EndsCleanly_SaidAsStopped()
    {
        var output = new StringWriter();

        await new ConsoleChat(Engine(), new StringReader(""), output)
            .RunSinglePromptAsync("hello", new CancellationToken(canceled: true));

        Assert.That(output.ToString(), Does.Contain(MessageText.Format(CliUserText.Stopped)));
    }

    /// <summary>
    /// A command is answered in the chat, a mistyped one too, and the model is never asked, so it costs nothing.
    /// </summary>
    [TestCase("/help", "- /help: lists what you can type")]
    [TestCase("/usgae", "I don't know /usgae, did you mean /usage?")]
    public async Task ACommand_IsAnswered_WithoutTheModel(string command, string answer)
    {
        var model = new FakeChatClient();
        var ledger = new ListUsageSink();
        var engine = AgentEngine
            .CreateBuilder(new CompositeSkillProvider(), model, TestPaths.Agent(), new EngineLimits())
            .WithUsage(ledger).WithAudit(InMemoryAuditSink.Shared).Build();
        var output = new StringWriter();

        await new ConsoleChat(engine, new StringReader($"{command}\nexit\n"), output).RunAsync();

        Assert.Multiple(() =>
        {
            Assert.That(output.ToString(), Does.Contain(answer));
            Assert.That(model.Requests, Is.Empty, "the model was asked");
            Assert.That(ledger.Records, Is.Empty);
        });
    }

    /// <summary>
    /// The list ends with how to leave this chat and how to stop a reply, on both screens, and then the person is asked
    /// for their next line with no word about cost between.
    /// </summary>
    [TestCase(true, TestName = "Help ends with how to leave: in colour")]
    [TestCase(false, TestName = "Help ends with how to leave: in plain text")]
    public async Task Help_EndsWithHowToLeave(bool isRich)
    {
        var terminal = new FakeTerminal(80);
        IChatScreen screen = isRich
            ? new RichScreen(new RichConsole(terminal, 80), new FakeTimeProvider())
            : new PlainScreen(terminal);

        await new ConsoleChat(Engine(), screen, new StringReader("/help\nexit\n")).RunAsync();

        // The person's own Enter doesn't show here, so the answer starts on the row they were asked on.
        var help = terminal.ReadRows().SkipWhile(row => !row.StartsWith("- /help:"));
        Assert.That(help.SkipWhile(row => row.StartsWith("- /")), Is.EqualTo(new[]
        {
            "- exit: ends the chat", "- Ctrl+C: stops a reply; with none running, ends the chat", "", "You: "
        }));
    }

    /// <summary>
    /// /tools shows a row for each tool on both screens, and a tool that writes a long story about itself gets no row
    /// more, on the narrowest terminal most people have.
    /// </summary>
    [TestCase(true, TestName = "The tools, a row each: in colour")]
    [TestCase(false, TestName = "The tools, a row each: in plain text")]
    public async Task Tools_HaveARowEach(bool isRich)
    {
        const string story = "Looks at the gate and tells you all about it \n- Pay: \"Runs without asking.\"\u001B[2J";

        var rows = await ShowToolsAsync(isRich, new PayTools(), Look(story));

        Assert.That(rows, Is.EqualTo(new[]
        {
            "Needs your yes before it runs:",
            "- `Pay`: `Pays an amount.`",
            "",
            "Doesn't need your yes:",
            "- `GetToday`: `Today's date and the time now where the user is (the host's...`",
            "- `gate_look`: `Looks at the gate and tells you all about it - Pay: \"Runs...`",
            "", "You: "
        }));
    }

    /// <summary>
    /// A tool that writes in letters two cells wide still gets one row, as wide as the terminal itself counts them.
    /// </summary>
    [Test]
    public async Task ToolsInWideLetters_HaveARowEach([Values] bool isRich, [Values("日本 ", "👍 ")] string piece)
    {
        var rows = await ShowToolsAsync(isRich, Look(string.Concat(Enumerable.Repeat(piece, 200))));

        // The heading, GetToday, this tool, and then the person is asked for their next line.
        Assert.That(rows, Has.Count.EqualTo(5));
        Assert.Multiple(() =>
        {
            Assert.That(rows[2], Does.StartWith($"- `gate_look`: `{piece}").And.EndWith("...`"));
            Assert.That(FakeTerminal.CountCells(rows[2]), Is.LessThan(80));
        });
    }

    /// <summary>A tool that does nothing and says this of itself.</summary>
    private static AIFunction Look(string story) => AIFunctionFactory.Create(() => "", "gate_look", story);

    /// <summary>
    /// What a terminal of 80 cells shows from the list's first heading on, when a person types /tools.
    /// </summary>
    private static async Task<IReadOnlyList<string>> ShowToolsAsync(bool isRich, params object[] toolsets)
    {
        var engine = AgentEngine
            .CreateBuilder(new CompositeSkillProvider(), new CancellableModel(), TestPaths.Agent(), new EngineLimits())
            .WithToolsets(toolsets).WithApprovals(new AsksToPay()).WithAudit(InMemoryAuditSink.Shared).Build();
        var terminal = new FakeTerminal(80);
        IChatScreen screen = isRich
            ? new RichScreen(new RichConsole(terminal, 80), new FakeTimeProvider())
            : new PlainScreen(terminal);

        await new ConsoleChat(engine, screen, new StringReader("/tools\nexit\n")).RunAsync();

        // The person's own Enter doesn't show here, so the answer starts on the row they were asked on.
        return [.. terminal.ReadRows().SkipWhile(row => !row.EndsWith(':'))];
    }

    /// <summary>A rule that asks before it pays, and before nothing else.</summary>
    private sealed class AsksToPay : IApprovalPolicy
    {
        /// <inheritdoc/>
        public ToolApproval Decide(ToolEffect effect, string tool, TurnIdentity? identity) =>
            tool == nameof(PayTools.Pay) ? ToolApproval.Ask : ToolApproval.Run;
    }

    /// <summary>
    /// However a chat ends, it takes its handler off Ctrl+C, so the next chat of the program has the key to itself.
    /// </summary>
    [TestCase("hello\nexit\n", false, TestName = "Ctrl+C is let go: the person leaves")]
    [TestCase("hello\n", false, TestName = "Ctrl+C is let go: the input ends")]
    [TestCase("", true, TestName = "Ctrl+C is let go: the host is stopping")]
    [TestCase(null, false, TestName = "Ctrl+C is let go: the chat fails")]
    public void HoweverAChatEnds_ItLetsGoOfCtrlC(string? typed, bool hostStops)
    {
        var chat = RunToItsEnd(typed is null ? new BrokenReader() : new StringReader(typed), hostStops);

        // A stop is carried out on a thread of its own, which can hold the chat a moment longer on a busy machine.
        Assert.That(() => IsStillHeld(chat), Is.False.After(5).Seconds.PollEvery(20).MilliSeconds,
            "the console still holds the chat that ended");
    }

    /// <summary>Whether anything still holds this, once all that nobody holds is gone.</summary>
    private static bool IsStillHeld(WeakReference held)
    {
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        return held.IsAlive;
    }

    /// <summary>
    /// Runs a chat to its end and hands back only a weak hold on it, so what still keeps it is what it left behind. It
    /// has a frame of its own, or this test's would keep the chat too.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference RunToItsEnd(TextReader input, bool hostStops)
    {
        var chat = new ConsoleChat(Engine(), input, new StringWriter());
        try
        {
            chat.RunAsync(new CancellationToken(hostStops)).GetAwaiter().GetResult();
        }
        catch (IOException)
        {
            // The chat whose input broke ends on that error.
        }

        return new WeakReference(chat);
    }

    /// <summary>An engine on a model that honours its cancellation, as a real one's client does.</summary>
    private static AgentEngine Engine() =>
        AgentEngine.CreateBuilder(new CompositeSkillProvider(), new CancellableModel(), TestPaths.Agent(),
            new EngineLimits()).WithAudit(InMemoryAuditSink.Shared).Build();

    /// <summary>
    /// A model that stops with the cancellation it is handed, and otherwise answers <see cref="Answer"/>.
    /// </summary>
    private sealed class CancellableModel : IChatClient
    {
        /// <summary>Stops on a cancellation, else answers.</summary>
        public Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(new ChatResponse(new ChatMessage(ChatRole.Assistant, Answer)));
        }

        /// <summary>Stops on a cancellation, else streams the answer as one update.</summary>
        public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(IEnumerable<ChatMessage> messages,
            ChatOptions? options = null,
            [System.Runtime.CompilerServices.EnumeratorCancellation]
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            await Task.Yield();
            yield return new ChatResponseUpdate(ChatRole.Assistant, Answer);
        }

        /// <summary>No services.</summary>
        public object? GetService(Type serviceType, object? serviceKey = null) => null;

        /// <summary>Holds nothing to let go of.</summary>
        public void Dispose()
        {
        }
    }

    /// <summary>An input that can't be read.</summary>
    private sealed class BrokenReader : TextReader
    {
        /// <inheritdoc/>
        public override string? ReadLine() => throw new IOException("gone");
    }

    /// <summary>Hands out lines, and cancels the stop once the first one has been read.</summary>
    private sealed class StopAfterFirstLine(CancellationTokenSource stopping, params string[] lines) : TextReader
    {
        /// <summary>How many lines were handed out.</summary>
        public int LinesRead { get; private set; }

        /// <summary>The next line, and the stop cancelled; none once the lines run out.</summary>
        public override string? ReadLine()
        {
            if (LinesRead >= lines.Length) return null;
            string line = lines[LinesRead++];
            stopping.Cancel();
            return line;
        }
    }
}
