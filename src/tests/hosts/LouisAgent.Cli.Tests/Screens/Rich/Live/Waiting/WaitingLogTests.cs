using LouisAgent.Abstractions.Tools;
using LouisAgent.Cli.Screens;
using LouisAgent.Cli.Screens.Plain;
using LouisAgent.Cli.Screens.Rich.Live;
using LouisAgent.Cli.Tests.Terminal;
using LouisAgent.Cli.Tests.Terminal.Time;
using LouisAgent.Core.Agent;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Prompting.Providers;
using Microsoft.Extensions.AI;
using DescriptionAttribute = System.ComponentModel.DescriptionAttribute;

namespace LouisAgent.Cli.Tests.Screens.Rich.Live.Waiting;

/// <summary>
/// What is logged while the person waits stands whole on rows of its own, and what turns goes on under it.
/// </summary>
[NonParallelizable]
public class WaitingLogTests
{
    /// <summary>What the model says once it is done.</summary>
    private const string Done = "All done.";

    /// <summary>What a tool reports in one go.</summary>
    private const string Report = "Moved the head\n  from 10 to 40 degrees\n  in 3 steps\n";

    /// <summary>What a line starts with that core itself logs of a call, as it starts and as it ends.</summary>
    private const string OfCore = "[TOOL] ";

    /// <summary>Longer than anything here takes.</summary>
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(20);

    /// <summary>
    /// A message of several rows takes the row that turned, which stands under it again at once and goes on from the
    /// picture it had.
    /// </summary>
    [Test]
    public async Task AMessage_StandsWhole_AndTheRowGoesOnUnderIt()
    {
        var clock = new WatchedClock();
        using var opened = new LoggedScreen(clock: clock);
        IReadOnlyList<string> logged, next;
        await using (opened.Screen.ShowWaiting([]))
        {
            clock.Advance(WaitingLine.Delay);
            LoggedScreen.Log("[WARN] The camera is gone\nand so is its light");
            logged = opened.Terminal.ReadRows();
            clock.Advance(WaitingLine.Pace);
            next = opened.Terminal.ReadRows();
        }

        const string first = "[WARN] The camera is gone", second = "      and so is its light";
        Assert.Multiple(() =>
        {
            Assert.That(logged, Is.EqualTo(new[] { first, second, "⠋ Thinking" }));
            Assert.That(next, Is.EqualTo(new[] { first, second, "⠙ Thinking" }));
            Assert.That(opened.Terminal.ReadRows(), Is.EqualTo(new[] { first, second, "" }));
        });
    }

    /// <summary>Before the wait shows, a message stands as it always does, and brings nothing with it.</summary>
    [Test]
    public async Task AMessageBeforeTheDelay_BringsNoRowWithIt()
    {
        var clock = new WatchedClock();
        using var opened = new LoggedScreen(clock: clock);
        await using var waiting = opened.Screen.ShowWaiting([]);

        LoggedScreen.Log("[INFO] one");

        Assert.That(opened.Terminal.ReadRows(), Is.EqualTo(new[] { "[INFO] one", "" }));
        Assert.That(clock.Left, Is.EqualTo(1), "it is being timed");
    }

    /// <summary>A line that comes in pieces shows once it is whole, and until then the row goes on turning.</summary>
    [Test]
    public async Task ALineInPieces_ShowsOnceItIsWhole()
    {
        var clock = new WatchedClock();
        using var opened = new LoggedScreen(clock: clock);
        await using var waiting = opened.Screen.ShowWaiting([]);
        clock.Advance(WaitingLine.Delay);

        Console.Error.Write("[INFO] half ");
        clock.Advance(WaitingLine.Pace);
        var half = opened.Terminal.ReadRows();
        Console.Error.WriteLine("a line");

        Assert.Multiple(() =>
        {
            Assert.That(half, Is.EqualTo(new[] { "⠙ Thinking" }));
            Assert.That(opened.Terminal.ReadRows(), Is.EqualTo(new[] { "[INFO] half a line", "⠙ Thinking" }));
        });
    }

    /// <summary>
    /// A tool that writes to stderr as it goes, and then a report of several lines, some in one write and some line by
    /// line. On the colour chat each is whole, with the row that turns under it until the result takes its place.
    /// </summary>
    [Test]
    public async Task AToolThatReports_StandsWhole_BesideTheRowThatTurns()
    {
        var clock = new WatchedClock();
        using var opened = new LoggedScreen(clock: clock);
        List<string> under = [];
        var tools = new ReportingTools(clock, () => under.Add(opened.Terminal.ReadRows()[^1]));

        await PlayAsync(opened.Screen, tools);

        Assert.Multiple(() =>
        {
            Assert.That(under, Has.Count.EqualTo(7).And.All.EndsWith(" Running MoveHead"));
            Assert.That(under.Distinct().Count(), Is.GreaterThan(1), "it turns");
            Assert.That(LeaveOutCore(opened.Terminal.ReadRows()).SkipWhile(row => row != "Assistant"), Is.EqualTo(new[]
            {
                "Assistant",
                "  > MoveHead ",
                "Step 1 of 3",
                "Step 2 of 3",
                "Step 3 of 3",
                "Moved the head",
                "        from 10 to 40 degrees",
                "        in 3 steps",
                "Joint 1 is warm",
                "Joint 2 is cold",
                "That was all",
                "    done: moved",
                Done,
                "",
                "You: "
            }));
            Assert.That(opened.Errors, Is.Empty, "all of it went to the screen");
        });
    }

    /// <summary>
    /// The plain chat has no such row and leaves stderr alone, so the same tool's lines go there to the letter and the
    /// chat holds none of them.
    /// </summary>
    [Test]
    public async Task OnThePlainScreen_TheSameTool_WritesToStderrItself()
    {
        var clock = new WatchedClock();
        var before = Console.Error;
        using StringWriter chat = new(), errors = new();
        Console.SetError(errors);
        try
        {
            await PlayAsync(new PlainScreen(chat), new ReportingTools(clock, () => { }));
        }
        finally
        {
            Console.SetError(before);
        }

        string[] lines =
        [
            "Step 1 of 3", "Step 2 of 3", "Step 3 of 3", .. Report.TrimEnd('\n').Split('\n'),
            "Joint 1 is warm", "Joint 2 is cold", "That was all", ""
        ];
        Assert.Multiple(() =>
        {
            Assert.That(LeaveOutCore(errors.ToString().ReplaceLineEndings("\n").Split('\n')), Is.EqualTo(lines));
            Assert.That(chat.ToString().ReplaceLineEndings("\n"),
                Does.Contain("  > MoveHead \n    done: moved\nAll done.").And.Not.Contain("Step").And.Not.Contain("⠋"));
            Assert.That(clock.Made, Is.Zero);
        });
    }

    /// <summary>
    /// The timer, the log, the reply and a screen that closes come from four threads at once. None waits for another
    /// for good, every message stands whole, and nothing of a wait is left.
    /// </summary>
    [Test]
    public void FourThreadsAtOnce_NeitherLockNorMix()
    {
        const int rounds = 300, messages = 5;
        for (int round = 0; round < rounds; round++)
        {
            var clock = new WatchedClock();
            using var opened = new LoggedScreen(clock: clock);
            using var together = new Barrier(4);
            Task[] all =
            [
                At(together, () =>
                {
                    clock.Advance(WaitingLine.Delay);
                    for (int picture = 0; picture < 10; picture++) clock.Advance(WaitingLine.Pace);
                }),
                At(together, () =>
                {
                    for (int at = 0; at < messages; at++) Console.Error.Write($"[INFO] {at}\nand more of it\n");
                }),
                At(together, () => ReplyAsync(opened.Screen).GetAwaiter().GetResult()),
                At(together, () => opened.Screen.Dispose())
            ];

            Assert.That(Task.WaitAll(all, Patience), Is.True, $"round {round}: they wait for each other");
            string[] rows = [.. opened.Terminal.ReadRows()];
            Assert.That(clock.Left, Is.Zero, $"round {round}: a timer is left");
            Assert.That(rows, Has.None.Contains("Thinking"), $"round {round}");
            // What came after the closing went to the program's own stderr.
            string[] logged = [.. rows.Concat(opened.Errors.Split('\n')).Where(row => row.StartsWith("[INFO] "))];
            Assert.That(logged, Is.EquivalentTo(Enumerable.Range(0, messages).Select(at => $"[INFO] {at}")));
            for (int row = 0; row < rows.Length; row++)
                if (rows[row].StartsWith("[INFO] "))
                    Assert.That(rows[row + 1], Is.EqualTo("      and more of it"), $"round {round}");
        }
    }

    /// <summary>Every picture is drawn and blanked in whole writes, one thread at a time.</summary>
    [Test]
    public async Task EveryPicture_HoldsTheLock()
    {
        var clock = new WatchedClock();
        using var opened = new LoggedScreen(clock: clock);
        List<bool> held = [];
        opened.Terminal.Writing += () => held.Add(opened.Way.IsWriting);

        await using (opened.Screen.ShowWaiting([]))
        {
            clock.Advance(WaitingLine.Delay);
            clock.Advance(WaitingLine.Pace);
        }

        Assert.That(held, Is.Not.Empty.And.All.True);
    }

    /// <summary>The lines without what core logs itself, which is about the same call and not the tool's.</summary>
    private static IEnumerable<string> LeaveOutCore(IEnumerable<string> lines) =>
        lines.Where(line => !line.StartsWith(OfCore, StringComparison.Ordinal));

    /// <summary>Three waits of a reply, each let go before its line is shown.</summary>
    private static async Task ReplyAsync(IChatScreen screen)
    {
        for (int piece = 0; piece < 3; piece++)
        {
            await using (screen.ShowWaiting([])) await Task.Yield();
            screen.ShowAnswer("A line of the answer\n");
        }
    }

    /// <summary>Does this on a thread of its own, once the others are there too.</summary>
    private static Task At(Barrier together, Action work) => Task.Factory.StartNew(() =>
    {
        together.SignalAndWait(Patience);
        work();
    }, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);

    /// <summary>One message to a model that calls the tool, and then is done.</summary>
    private static Task PlayAsync(IChatScreen screen, ReportingTools tools)
    {
        var call = new FunctionCallContent("c1", nameof(ReportingTools.MoveHead));
        var model = new FakeChatClient(
            _ => new ChatResponse(new ChatMessage(ChatRole.Assistant, [call])),
            _ => new ChatResponse(new ChatMessage(ChatRole.Assistant, Done)));
        var engine = AgentEngine.CreateBuilder(new CompositeSkillProvider(), model, TestPaths.Agent(),
            new EngineLimits()).WithToolsets([tools]).WithAudit(InMemoryAuditSink.Shared).Build();
        return new ConsoleChat(engine, screen, new StringReader("move\nexit\n")).RunAsync();
    }

    /// <summary>A tool that says how far it is, a line a second, and ends with a report.</summary>
    private sealed class ReportingTools(WatchedClock clock, Action written)
    {
        /// <summary>Moves nothing, and says what it did.</summary>
        [Description("Moves the head.")]
        [ToolEffect(ReadOnly = true)]
        public string MoveHead()
        {
            for (int step = 1; step <= 3; step++) Write(() => Console.Error.WriteLine($"Step {step} of 3"));
            Write(() => Console.Error.Write(Report));
            Write(() => Console.Error.WriteLine("Joint 1 is warm"));
            Write(() => Console.Error.WriteLine("Joint 2 is cold"));
            Write(() => Console.Error.WriteLine("That was all"));
            return "moved";
        }

        /// <summary>Works for a second, in which the row turns, and writes something.</summary>
        private void Write(Action write)
        {
            // In the steps a clock takes: the delay, and then a picture at a time.
            clock.Advance(WaitingLine.Delay);
            clock.Advance(WaitingLine.Pace);
            write();
            written();
        }
    }
}
