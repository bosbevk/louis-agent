using LouisAgent.Cli.Screens.Rich;
using LouisAgent.Cli.Screens.Rich.Live;
using Microsoft.Extensions.AI;

namespace LouisAgent.Cli.Tests.Screens.Rich.Live.Waiting;

/// <summary>
/// However a wait ends, the row that turned is blank before anything else is shown, and no timer outlives it.
/// </summary>
public class WaitingEndTests
{
    /// <summary>What the model says once it is done.</summary>
    private const string Done = "All done.";

    /// <summary>Longer than anything here takes.</summary>
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(20);

    /// <summary>The chat that is slow.</summary>
    private SlowChat _slow = null!;

    /// <summary>Opens it.</summary>
    [SetUp]
    public void OpenChat() => _slow = new SlowChat();

    /// <summary>Closes it.</summary>
    [TearDown]
    public void CloseChat() => _slow.Dispose();

    /// <summary>
    /// It is gone by the time the person can answer, and turns again while the tool they said yes to runs. The result
    /// and the answer stand as they would without it.
    /// </summary>
    [Test]
    public async Task TheSpinner_IsGone_BeforeTheQuestion()
    {
        IReadOnlyList<string> asked = [];
        int left = -1;
        var person = new SlowChat.Typing("pay", "y", "exit");
        person.Reading = line =>
        {
            if (line == 2) (asked, left) = (_slow.Terminal.ReadRows(), _slow.Clock.Left);
        };

        await _slow.Start(person, _ => _slow.Wait(SlowChat.Pay(5)), _ => _slow.Wait(new TextContent(Done))).RunAsync();

        string[] rows = [.. _slow.Terminal.ReadRows().SkipWhile(row => row != "Assistant")];
        Assert.Multiple(() =>
        {
            Assert.That(_slow.LastRows, Is.EqualTo(new[] { SlowChat.Thinking, "⠋ Running Pay", SlowChat.Thinking }));
            Assert.That(asked.TakeLast(6), Is.EqualTo(new[]
            {
                "Assistant",
                "╭───────────────────╮",
                "│ waiting for a yes │",
                "│ Run Pay amount=5? │",
                "╰───────────────────╯",
                "  Pay? [y] yes, [a] yes for this chat, [n] no: "
            }));
            Assert.That(left, Is.Zero, "no timer runs beside a question");
            Assert.That(rows.Skip(5), Is.EqualTo(new[]
            {
                "  Pay? [y] yes, [a] yes for this chat, [n] no:   > Pay amount=5",
                "    done: paid 5",
                Done,
                "",
                "You: "
            }));
            Assert.That(_slow.Clock.Left, Is.Zero);
        });
    }

    /// <summary>
    /// A picture can be on its way to the terminal just as the wait ends. Whoever ends it waits for that, or the row
    /// would show over what comes next.
    /// </summary>
    [Test]
    public async Task TheEndOfAWait_WaitsForThePictureOnItsWay()
    {
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var goOn = new ManualResetEventSlim();
        _slow.Screen.StartReply();
        var waiting = _slow.Screen.ShowWaiting([]);
        Assert.That(waiting, Is.Not.Null);
        _slow.Clock.GoingOff = () =>
        {
            started.SetResult();
            goOn.Wait(Patience);
        };
        var drawing = Task.Run(() => _slow.Clock.Advance(WaitingLine.Delay));
        await started.Task.WaitAsync(Patience);

        var ending = waiting!.DisposeAsync();
        bool endedEarly = ending.IsCompleted;
        goOn.Set();
        await ending;
        var after = _slow.Terminal.ReadRows();
        await drawing;

        Assert.Multiple(() =>
        {
            Assert.That(endedEarly, Is.False);
            Assert.That(after, Is.EqualTo(new[] { "", "Assistant", "" }));
            Assert.That(_slow.Clock.Left, Is.Zero);
        });
    }

    /// <summary>
    /// However a reply breaks off while it turns, its row is blank, no timer is left, and a call that came just then
    /// isn't paid.
    /// </summary>
    [TestCase("a stop", "[stopped]")]
    [TestCase("an error", "Error: no model")]
    public async Task AReplyThatBreaksOff_LeavesNothingOfIt(string how, string said)
    {
        ConsoleChat? chat = null;
        chat = _slow.Start(new SlowChat.Typing("pay", "exit"), _ =>
        {
            var reply = _slow.Wait(SlowChat.Pay(5));
            if (how is "an error") throw new InvalidOperationException("no model");
            chat!.TryStopReply();
            return reply;
        });

        await chat.RunAsync();

        string[] rows = [.. _slow.Terminal.ReadRows().SkipWhile(row => row != "Assistant")];
        Assert.Multiple(() =>
        {
            Assert.That(_slow.LastRows, Is.EqualTo(new[] { SlowChat.Thinking }));
            Assert.That(rows, Does.Contain(said));
            Assert.That(rows, Has.None.Contains("Thinking"));
            Assert.That(_slow.Paid, Is.Empty);
            Assert.That(_slow.Clock.Left, Is.Zero);
        });
    }

    /// <summary>The input that ends at a question ends the chat too, with the row blank and no timer left.</summary>
    [Test]
    public async Task AnInputThatEnds_LeavesNothingOfIt()
    {
        await _slow.Start(new SlowChat.Typing("pay"), _ => _slow.Wait(SlowChat.Pay(5))).RunAsync();

        Assert.Multiple(() =>
        {
            Assert.That(_slow.LastRows, Is.EqualTo(new[] { SlowChat.Thinking }));
            Assert.That(_slow.Terminal.ReadRows(), Has.None.Contains("Thinking"));
            Assert.That(_slow.Paid, Is.Empty);
            Assert.That(_slow.Clock.Left, Is.Zero);
        });
    }

    /// <summary>A screen that closes in the middle of a wait blanks the row, and nothing is drawn after it.</summary>
    [Test]
    public async Task AScreenThatCloses_StopsIt()
    {
        _slow.Screen.StartReply();
        var waiting = _slow.Screen.ShowWaiting([]);
        _slow.WaitLong();

        _slow.Screen.Dispose();
        int left = _slow.Clock.Left;
        var closed = _slow.Terminal.ReadRows();
        bool isWritten = false;
        _slow.Terminal.Writing += () => isWritten = true;
        _slow.Clock.Advance(WaitingLine.Pace);
        if (waiting is not null) await waiting.DisposeAsync();

        Assert.Multiple(() =>
        {
            Assert.That(_slow.Waits, Is.EqualTo(new[] { new[] { "", "Assistant", SlowChat.Thinking } }));
            Assert.That(left, Is.Zero);
            Assert.That(closed, Is.EqualTo(new[] { "", "Assistant", "" }));
            Assert.That(isWritten, Is.False, "the terminal is given back");
            Assert.That(_slow.Screen.ShowWaiting([]), Is.Null, "nothing starts on a closed screen");
        });
    }

    /// <summary>
    /// A row that can't be blanked as the terminal is given back stays, since after that nothing is written there.
    /// </summary>
    [Test]
    public void AfterTheClosing_NothingIsBlanked()
    {
        var way = new RichConsole(_slow.Terminal, 80);
        way.TryShowWaiting("⠋", "Thinking");
        int written = 0;
        _slow.Terminal.Writing += () =>
        {
            if (++written == 1) throw new IOException("gone");
        };

        way.Dispose();
        way.EndWaiting();

        Assert.That(written, Is.EqualTo(1));
    }

    /// <summary>
    /// A picture that can't be drawn ends the turning and no more: the program goes on, and so does the chat, with
    /// nothing of that picture left, or of the one it was to replace.
    /// </summary>
    [TestCase("⠋ Thi", TestName = "A timer that fails: in the middle of a picture's words")]
    [TestCase(SlowChat.Thinking, TestName = "A timer that fails: as it blanks the picture before")]
    public async Task ATimerThatFails_NeverBringsTheChatDown(string at)
    {
        int failed = 0;
        var terminal = _slow.Terminal;
        terminal.Writing += () =>
        {
            if (failed == 0 && terminal.UnknownCodes.Count == 0 && terminal.ReadRows()[^1] == at)
            {
                failed++;
                throw new ObjectDisposedException("screen");
            }
        };

        await _slow.Start(new SlowChat.Typing("hello", "exit"), _ =>
        {
            _slow.WaitLong();
            _slow.Clock.Advance(WaitingLine.Pace);
            return new ChatResponse(new ChatMessage(ChatRole.Assistant, Done));
        }).RunAsync();

        Assert.Multiple(() =>
        {
            Assert.That(failed, Is.EqualTo(1));
            Assert.That(terminal.ReadRows().SkipWhile(row => row != "Assistant"),
                Is.EqualTo(new[] { "Assistant", Done, "", "You: " }));
            Assert.That(_slow.Clock.Left, Is.Zero);
        });
    }
}
