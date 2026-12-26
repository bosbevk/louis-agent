using LouisAgent.Cli.Messages.Holes;
using LouisAgent.Cli.Screens;
using LouisAgent.Cli.Screens.Rich;
using LouisAgent.Cli.Tests.Paying;
using LouisAgent.Cli.Tests.Terminal;
using LouisAgent.Cli.Tests.Terminal.Keys;
using LouisAgent.Core.Agent;
using LouisAgent.Core.Agent.Approvals;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Prompting.Providers;
using Microsoft.Extensions.AI;

namespace LouisAgent.Cli.Tests.Screens.Rich.Live;

/// <summary>
/// While the rich chat is open a log line waits for a place of its own: never in a row, in a question or where a person
/// types, and never making whoever logs wait for the person.
/// </summary>
[NonParallelizable]
public class ScreenLogTests
{
    /// <summary>What the model says once it is done.</summary>
    private const string Done = "All done.";

    /// <summary>The line a call to pay 5 is answered on.</summary>
    private const string Answers = "  Pay? [y] yes, [a] yes for this chat, [n] no: ";

    /// <summary>
    /// Whoever logs at a question goes on at once, the question stands as it was, and the lines come in their order
    /// right under the answer.
    /// </summary>
    [Test]
    public async Task ALogLineAtAQuestion_WaitsForTheAnswer()
    {
        using var opened = new LoggedScreen();
        IReadOnlyList<string> before = [], after = [];
        var person = new Person(opened.Terminal, "pay", "y", "exit");
        person.Before(2, () =>
        {
            before = opened.Terminal.ReadRows();
            LoggedScreen.Log("[ERROR] The camera is gone");
            LoggedScreen.Log("[INFO] It is back");
            after = opened.Terminal.ReadRows();
        });

        await Chat(opened, person, _ => Reply(Pay(5)), _ => Reply(new TextContent(Done))).RunAsync();

        Assert.Multiple(() =>
        {
            Assert.That(after, Is.EqualTo(before));
            Assert.That(RowsFrom(opened, Answers).Take(4), Is.EqualTo(new[]
            {
                $"{Answers}y", "[ERROR] The camera is gone", "[INFO] It is back", "  > Pay amount=5"
            }));
        });
    }

    /// <summary>
    /// However much is logged at a question, whoever logs never waits, the question stays the last thing on the screen,
    /// and the newest lines come after the answer with how many were left out.
    /// </summary>
    [Test]
    public async Task AFloodAtAQuestion_NeverWaits_AndLeavesTheQuestionLast()
    {
        using var opened = new LoggedScreen(200);
        // Each is a hundred characters with its line break, so a thousand of them fit.
        string[] messages = [.. Enumerable.Range(0, 2_000).Select(at => $"[INFO] {at:D4} ".PadRight(99, '.'))];
        IReadOnlyList<string> before = [], after = [];
        var person = new Person(opened.Terminal, "pay", "y", "exit");
        person.Before(2, () =>
        {
            before = opened.Terminal.ReadRows();
            LoggedScreen.OnAnotherThread(() =>
            {
                foreach (string message in messages) Console.Error.Write($"{message}\n");
            });
            after = opened.Terminal.ReadRows();
        });

        await Chat(opened, person, _ => Reply(Pay(5)), _ => Reply(new TextContent(Done))).RunAsync();

        string[] rows = [.. RowsFrom(opened, Answers).Take(1_003)];
        Assert.Multiple(() =>
        {
            Assert.That(after, Is.EqualTo(before));
            Assert.That(rows[1], Does.StartWith("Older log messages left out: 1000. An error may be among them."));
            Assert.That(rows[2..^1], Is.EqualTo(messages[1_000..]));
            Assert.That(rows[^1], Is.EqualTo("  > Pay amount=5"));
        });
    }

    /// <summary>
    /// With a second question to come, what waited stands above its box. What is logged while that box and its answer
    /// line are drawn waits too, or it would push them apart.
    /// </summary>
    [Test]
    public async Task TheLogComesAboveTheNextQuestion_NeverInsideIt()
    {
        using var opened = new LoggedScreen();
        var terminal = opened.Terminal;
        bool isLogging = false, isAsked = false;
        terminal.Writing += () =>
        {
            if (isLogging || isAsked || terminal.UnknownCodes.Count > 0) return;
            // Only a question's box starts at the edge, since the card stands beside the mark.
            if (terminal.ReadRows().Count(row => row.StartsWith('╭')) < 2) return;
            isLogging = true;
            // From the writing thread itself, which its own lock doesn't hold up.
            Console.Error.Write("[INFO] while it is drawn\n");
            isLogging = false;
        };
        IReadOnlyList<string> second = [];
        var person = new Person(terminal, "pay both", "n", "n", "exit");
        person.Before(2, () => LoggedScreen.Log("[INFO] at the first"));
        person.Before(3, () =>
        {
            isAsked = true;
            second = terminal.ReadRows();
        });

        await Chat(opened, person, _ => Reply(Pay(5), Pay(7)), _ => Reply(new TextContent(Done))).RunAsync();

        Assert.Multiple(() =>
        {
            Assert.That(second.TakeLast(7), Is.EqualTo(new[]
            {
                $"{Answers}n",
                "[INFO] at the first",
                "╭───────────────────╮",
                "│ waiting for a yes │",
                "│ Run Pay amount=7? │",
                "╰───────────────────╯",
                Answers
            }));
            Assert.That(terminal.ReadRows().Skip(second.Count).First(), Is.EqualTo("[INFO] while it is drawn"));
        });
    }

    /// <summary>
    /// A stop at a question says so first, on a row of its own, and lets the log out under it. A second Ctrl+C before
    /// the chat has moved on lets nothing out.
    /// </summary>
    [Test]
    public async Task AStopAtAQuestion_SaysStopped_ThenLetsTheLogOut()
    {
        using var opened = new LoggedScreen();
        ConsoleChat? chat = null;
        IReadOnlyList<string> before = [], after = [];
        // No line comes in after Ctrl+C, and nothing ends the row.
        var person = new Person(opened.Terminal, "pay", null, "exit");
        person.Before(2, () =>
        {
            before = opened.Terminal.ReadRows();
            LoggedScreen.Log("[INFO] one");
            LoggedScreen.OnAnotherThread(() => chat!.OnCtrlC());
            LoggedScreen.Log("[INFO] two");
            LoggedScreen.OnAnotherThread(() => chat!.OnCtrlC());
            after = opened.Terminal.ReadRows();
        });
        chat = Chat(opened, person, _ => Reply(Pay(5)));

        await chat.RunAsync();

        Assert.Multiple(() =>
        {
            Assert.That(after, Is.EqualTo(before));
            Assert.That(RowsFrom(opened, Answers), Is.EqualTo(new[]
            {
                Answers, "[stopped]", "", "[INFO] one", "[INFO] two", "You: exit", ""
            }));
        });
    }

    /// <summary>An input that ends at a question leaves its row open, so the log waits for the reply's end.</summary>
    [Test]
    public void AnInputThatEndsAtAQuestion_LeavesItsRowAlone()
    {
        using var opened = new LoggedScreen();
        opened.Screen.ShowQuestion(new AskToRunHoles("Pay", "amount=5"), isAskedEachTime: false);
        LoggedScreen.Log("[INFO] one");

        opened.Screen.EndReply();

        Assert.That(RowsFrom(opened, Answers), Is.EqualTo(new[] { Answers, "", "[INFO] one", "" }));
    }

    /// <summary>The row a person types their message on is theirs too, so the log comes under it.</summary>
    [Test]
    public async Task ALogLineAtYou_WaitsForTheLine()
    {
        using var opened = new LoggedScreen();
        var person = new Person(opened.Terminal, "hello", "", "/skills", "exit");
        foreach (int read in new[] { 1, 2, 3 }) person.Before(read, () => LoggedScreen.Log($"[INFO] at {read}"));

        await Chat(opened, person, _ => Reply(new TextContent(Done))).RunAsync();

        string[] rows = [.. RowsFrom(opened, "You: ")];
        Assert.Multiple(() =>
        {
            Assert.That(rows.Take(7),
                Is.EqualTo(new[] { "You: hello", "[INFO] at 1", "", "Assistant", Done, "", "You: " }));
            Assert.That(rows.Skip(7).Take(4), Is.EqualTo(new[] { "[INFO] at 2", "You: /skills", "[INFO] at 3", "" }));
        });
    }

    /// <summary>
    /// Where the chat reads the keys itself the log doesn't wait for Enter: it comes above the message that is being
    /// typed, one logged before the first key too, and the text and its cursor stay.
    /// </summary>
    [Test]
    public async Task ALogLineAtYou_ComesAboveTheText_WhereTheChatReadsTheKeys()
    {
        using var keys = new FakeKeys();
        using var opened = new LoggedScreen(keys: keys);
        opened.Screen.AskForMessage();
        LoggedScreen.Log("[INFO] before the read");

        var reading = Task.Run(opened.Lines!.ReadLine).WaitAsync(FakeKeys.Patience);
        keys.WaitUntilAsked();
        keys.Press("helo");
        keys.Press(ConsoleKey.LeftArrow);
        keys.WaitUntilAsked();
        LoggedScreen.Log("[ERROR] The camera is gone");
        var typing = opened.Terminal.ReadRowsWithCursor();
        keys.Press("l\r");
        string? line = await reading;
        LoggedScreen.Log("[INFO] after the Enter");

        Assert.Multiple(() =>
        {
            Assert.That(typing,
                Is.EqualTo(new[] { "[INFO] before the read", "[ERROR] The camera is gone", "You: hel|o" }));
            Assert.That(line, Is.EqualTo("hello"));
            Assert.That(opened.Terminal.ReadRows().Skip(2),
                Is.EqualTo(new[] { "You: hello", "[INFO] after the Enter", "" }));
        });
    }

    /// <summary>
    /// At a question it waits for the answer there too, also while that is half typed, so nothing comes between the
    /// call and the yes.
    /// </summary>
    [Test]
    public async Task ALogLineAtAQuestion_WaitsForTheAnswer_WhereTheChatReadsTheKeys()
    {
        using var keys = new FakeKeys();
        using var opened = new LoggedScreen(keys: keys);
        opened.Screen.ShowQuestion(new AskToRunHoles("Pay", "amount=5"), isAskedEachTime: false);

        var reading = Task.Run(opened.Lines!.ReadLine).WaitAsync(FakeKeys.Patience);
        keys.WaitUntilAsked();
        keys.Press("y");
        keys.WaitUntilAsked();
        LoggedScreen.Log("[ERROR] The camera is gone");
        var typing = RowsFrom(opened, Answers).ToArray();
        keys.Press("\r");
        await reading;
        var answered = RowsFrom(opened, Answers).ToArray();
        opened.Screen.ShowCall(new ToolCallStatusHoles("Pay", "amount=5"));

        Assert.Multiple(() =>
        {
            Assert.That(typing, Is.EqualTo(new[] { $"{Answers}y" }));
            Assert.That(answered, Is.EqualTo(new[] { $"{Answers}y", "" }), "the reply says first what became of it");
            Assert.That(RowsFrom(opened, Answers).Take(3), Is.EqualTo(new[]
            {
                $"{Answers}y", "[ERROR] The camera is gone", "  > Pay amount=5"
            }));
        });
    }

    /// <summary>
    /// In the middle of an answer the log waits for the line break, also one in the middle of a piece, and then the
    /// answer goes on.
    /// </summary>
    [Test]
    public void ALogLineMidAnswer_WaitsForTheLineBreak()
    {
        using var opened = new LoggedScreen();
        opened.Screen.ShowAnswer("The first ");
        LoggedScreen.Log("[INFO] one");
        opened.Screen.ShowAnswer("line,\nthe second");
        LoggedScreen.Log("[INFO] two");
        LoggedScreen.Log("[INFO] three");
        opened.Screen.ShowAnswer(" line\r");
        LoggedScreen.Log("[INFO] four");

        opened.Screen.ShowAnswer("\nand the third.");
        opened.Screen.ShowAnswer("\r\n\r");
        // A blank line that has come half.
        LoggedScreen.Log("[INFO] five");
        opened.Screen.ShowAnswer("\nThe end");

        Assert.That(opened.Terminal.ReadRows(), Is.EqualTo(new[]
        {
            "The first line,", "[INFO] one", "the second line", "[INFO] two", "[INFO] three", "[INFO] four",
            "and the third.", "", "[INFO] five", "The end"
        }));
    }

    /// <summary>A reply that breaks off says why before the log that waited.</summary>
    [Test]
    public void AReplyThatFails_SaysWhy_ThenLetsTheLogOut()
    {
        using var opened = new LoggedScreen();
        opened.Screen.ShowAnswer("Half a");
        LoggedScreen.Log("[ERROR] The model is gone");

        opened.Screen.ShowNotice(ChatNotice.Failed, "\nError: no model\n");

        Assert.That(opened.Terminal.ReadRows(),
            Is.EqualTo(new[] { "Half a", "Error: no model", "", "[ERROR] The model is gone", "" }));
    }

    /// <summary>
    /// A log line that comes while the chat is writing waits for that one write and for nothing else, and then for the
    /// end of the row it finds there.
    /// </summary>
    [Test]
    public void ALogLineDuringAWrite_WaitsForThatWriteAlone_AndLandsInNoRow()
    {
        using var opened = new LoggedScreen();
        var logging = new Thread(() => Console.Error.Write("[INFO] one\n")) { IsBackground = true };
        bool waited = false;
        opened.Terminal.Writing += () =>
        {
            if (logging.ThreadState.HasFlag(ThreadState.Unstarted))
            {
                logging.Start();
                // It has come to the terminal and found it taken.
                waited = SpinWait.SpinUntil(() => logging.ThreadState.HasFlag(ThreadState.WaitSleepJoin),
                    TimeSpan.FromSeconds(20));
            }
        };

        opened.Screen.ShowAnswer("Half a row");
        bool ended = logging.Join(TimeSpan.FromSeconds(20));
        var during = opened.Terminal.ReadRows();
        opened.Screen.ShowAnswer(" more\n");

        Assert.Multiple(() =>
        {
            Assert.That(waited, Is.True);
            Assert.That(ended, Is.True, "the row is still open, and it doesn't wait for that");
            Assert.That(during, Is.EqualTo(new[] { "Half a row" }));
            Assert.That(opened.Terminal.ReadRows(), Is.EqualTo(new[] { "Half a row more", "[INFO] one", "" }));
        });
    }

    /// <summary>Lines of a log are written one whole write at a time too.</summary>
    [Test]
    public void EveryLogWrite_HoldsTheLock()
    {
        using var opened = new LoggedScreen();
        List<bool> held = [];
        opened.Terminal.Writing += () => held.Add(opened.Way.IsWriting);

        LoggedScreen.Log("[INFO] at once");
        opened.Screen.AskForMessage();
        LoggedScreen.Log("[INFO] it waits");
        opened.Screen.Dispose();

        Assert.That(held, Is.Not.Empty.And.All.True);
    }

    /// <summary>The rows from the first one that starts so.</summary>
    private static IEnumerable<string> RowsFrom(LoggedScreen opened, string start) =>
        opened.Terminal.ReadRows().SkipWhile(row => !row.StartsWith(start, StringComparison.Ordinal));

    /// <summary>A chat on this screen with a model that gives these replies in turn.</summary>
    private static ConsoleChat Chat(LoggedScreen opened, Person person,
        params Func<IList<ChatMessage>, ChatResponse>[] replies)
    {
        var engine = AgentEngine.CreateBuilder(new CompositeSkillProvider(), new FakeChatClient(replies),
                TestPaths.Agent(), new EngineLimits())
            .WithToolsets([new PayTools()]).WithApprovals(AskBeforeDestructive.Instance)
            .WithAudit(InMemoryAuditSink.Shared).Build();
        return new ConsoleChat(engine, opened.Screen, person);
    }

    /// <summary>One reply of the model's.</summary>
    private static ChatResponse Reply(params AIContent[] contents) =>
        new(new ChatMessage(ChatRole.Assistant, contents));

    /// <summary>A call to pay the amount, which the person is asked about.</summary>
    private static FunctionCallContent Pay(int amount) => new($"{Guid.NewGuid():N}", nameof(PayTools.Pay),
        new Dictionary<string, object?> { ["amount"] = amount });

    /// <summary>
    /// Someone who types these lines, each shown with their Enter as a terminal does. Where there is none, no line
    /// comes in and nothing shows.
    /// </summary>
    private sealed class Person(FakeTerminal terminal, params string?[] lines) : TextReader
    {
        /// <summary>What happens while a line is waited for, by its number.</summary>
        private readonly Dictionary<int, Action> _before = [];

        /// <summary>How many lines were asked for.</summary>
        private int _reads;

        /// <summary>Has this happen while the line of this number is waited for, the first being one.</summary>
        public void Before(int line, Action happens) => _before[line] = happens;

        /// <inheritdoc/>
        public override string? ReadLine()
        {
            _reads++;
            if (_before.TryGetValue(_reads, out var happens)) happens();
            if (_reads > lines.Length || lines[_reads - 1] is not { } line) return null;
            foreach (char key in $"{line}\n") terminal.Echo(key);
            return line;
        }
    }
}
