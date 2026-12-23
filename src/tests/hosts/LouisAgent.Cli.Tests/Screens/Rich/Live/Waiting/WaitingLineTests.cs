using LouisAgent.Cli.Replies;
using LouisAgent.Cli.Screens.Rich;
using LouisAgent.Cli.Screens.Rich.Boxes;
using LouisAgent.Cli.Screens.Rich.Live;
using LouisAgent.Cli.Tests.Terminal;
using LouisAgent.SessionStream.Wire.Requests.Approvals;
using Microsoft.Extensions.AI;

namespace LouisAgent.Cli.Tests.Screens.Rich.Live.Waiting;

/// <summary>
/// A row turns while the person waits, and says what for. It comes only after a while, only on a row that is free, and
/// never takes more than that one.
/// </summary>
public class WaitingLineTests
{
    /// <summary>The chat that is slow.</summary>
    private SlowChat _slow = null!;

    /// <summary>Opens it.</summary>
    [SetUp]
    public void OpenChat() => _slow = new SlowChat();

    /// <summary>Closes it.</summary>
    [TearDown]
    public void CloseChat() => _slow.Dispose();

    /// <summary>
    /// Nothing shows until the delay is over. Then one row turns where the answer will come, its picture in the chat's
    /// colour and its words in none.
    /// </summary>
    [Test]
    public async Task AfterTheDelay_TheWaitShows()
    {
        _slow.Screen.StartReply();
        await using var waiting = _slow.Screen.ShowWaiting([]);

        _slow.Clock.Advance(WaitingLine.Delay - TimeSpan.FromMilliseconds(1));
        var early = _slow.Terminal.ReadRows();
        _slow.Clock.Advance(TimeSpan.FromMilliseconds(1));
        var first = _slow.Terminal.ReadRows();
        _slow.Clock.Advance(WaitingLine.Pace);
        var second = _slow.Terminal.ReadRows();

        Assert.Multiple(() =>
        {
            Assert.That(early, Is.EqualTo(new[] { "", "Assistant", "" }));
            Assert.That(first, Is.EqualTo(new[] { "", "Assistant", SlowChat.Thinking }));
            Assert.That(second, Is.EqualTo(new[] { "", "Assistant", "⠙ Thinking" }));
            Assert.That(_slow.Terminal.ReadLetters()[2].Select(letter => letter.Colour).Distinct(),
                Is.EqualTo(new[] { "\u001B[36m", "" }));
            Assert.That(_slow.Terminal.IsColoured, Is.False);
        });
    }

    /// <summary>A reply whose every piece comes in time never shows it, though each wait was timed.</summary>
    [Test]
    public async Task AQuickReply_NeverDrawsOne()
    {
        // This one knows no code that blanks a row, so a single picture would fail the test.
        var strict = new FakeTerminal(80);
        using var screen = new RichScreen(new RichConsole(strict, 80), _slow.Clock);
        var quick = WaitingLine.Delay - TimeSpan.FromMilliseconds(1);

        await new TurnPrinter(screen, new CallStates()).PrintAsync(Turn());

        Assert.Multiple(() =>
        {
            Assert.That(strict.ReadRows(), Is.EqualTo(new[] { "One", "Two", "" }));
            Assert.That(_slow.Clock.Made, Is.EqualTo(3), "before each piece, and before the end");
            Assert.That(_slow.Clock.Left, Is.Zero);
        });

        async IAsyncEnumerable<ChatResponseUpdate> Turn()
        {
            foreach (string piece in new[] { "One\n", "Two\n" })
            {
                _slow.Clock.Advance(quick);
                yield return SlowChat.Says(piece);
            }

            _slow.Clock.Advance(quick);
            await Task.CompletedTask;
        }
    }

    /// <summary>
    /// The first words take its row. In the middle of a row nothing turns, however long the next piece takes, and at
    /// the start of one it does again.
    /// </summary>
    [Test]
    public async Task ItTurnsOnlyWhereARowIsFree()
    {
        await new TurnPrinter(_slow.Screen, new CallStates()).PrintAsync(Turn());

        Assert.Multiple(() =>
        {
            Assert.That(_slow.Waits, Is.EqualTo(new[]
            {
                new[] { SlowChat.Thinking }, ["Half a row"], ["Half a row and the rest", SlowChat.Thinking]
            }));
            Assert.That(_slow.Terminal.ReadRows(), Is.EqualTo(new[] { "Half a row and the rest", "" }));
        });

        async IAsyncEnumerable<ChatResponseUpdate> Turn()
        {
            foreach (string piece in new[] { "Half a row", " and the rest\n" })
            {
                _slow.WaitLong();
                yield return SlowChat.Says(piece);
            }

            _slow.WaitLong();
            await Task.CompletedTask;
        }
    }

    /// <summary>Two calls the person said yes to run together, and the row says how many.</summary>
    [Test]
    public async Task TwoCalls_AreCounted()
    {
        await _slow.Start(new SlowChat.Typing("pay both", "y", "y", "exit"),
            _ => new ChatResponse(new ChatMessage(ChatRole.Assistant, [SlowChat.Pay(5), SlowChat.Pay(7)])),
            _ => _slow.Wait(new TextContent("All done."))).RunAsync();

        Assert.That(_slow.LastRows.First(), Is.EqualTo("⠋ Running 2 tools"));
    }

    /// <summary>
    /// A call the person refused is never said to run, however long the answer for it takes, beside another call and
    /// alone.
    /// </summary>
    [Test]
    public async Task ARefusedCall_IsNeverSaidToRun()
    {
        FunctionCallContent refused = SlowChat.Pay(7), runs = SlowChat.Pay(5);
        var calls = new CallStates();
        calls.MarkAnswered([new ToolApprovalRequestContent("r1", refused)], [ApprovalChoice.Rejected]);

        await new TurnPrinter(_slow.Screen, calls).PrintAsync(Turn());

        Assert.That(_slow.LastRows, Is.EqualTo(new[] { SlowChat.Thinking, "⠋ Running Pay" }));

        async IAsyncEnumerable<ChatResponseUpdate> Turn()
        {
            foreach (var call in new[] { refused, runs })
            {
                yield return new ChatResponseUpdate(ChatRole.Assistant, [call]);
                _slow.WaitLong();
            }

            await Task.CompletedTask;
        }
    }

    /// <summary>
    /// A name can be longer than a row and hold a code. It stands on the one row all the same, or blanking that would
    /// leave the rest of it behind, and the last cell stays free, since a full row starts the next one.
    /// </summary>
    [Test]
    public async Task ALongName_StaysOnItsRow([Values(1, 2, 3, 20, 80)] int width)
    {
        var (terminal, screen) = _slow.Open(width);
        using var closing = screen;
        await using (screen.ShowWaiting([$"日本\u001B[2J\n{new string('x', 200)}"]))
        {
            _slow.Clock.Advance(WaitingLine.Delay);
            var rows = terminal.ReadRows();
            Assert.That(rows, Has.Count.EqualTo(1));
            Assert.That(FakeTerminal.CountCells(rows[0]), Is.LessThan(width));
            if (width == 80) Assert.That(rows[0], Does.StartWith(@"⠋ Running 日本\u001B[2J\nxxx"));
            if (width == 20) Assert.That(rows[0], Is.EqualTo(@"⠋ Running 日本\u001"));
        }

        Assert.That(terminal.ReadRows(), Is.EqualTo(new[] { "" }));
    }

    /// <summary>
    /// A terminal can be held up for as long as someone selects text in it. While one picture waits for it no other is
    /// timed, so they don't come one after the other once it goes on, nor take a thread each.
    /// </summary>
    [Test]
    public async Task ATerminalThatIsHeldUp_GetsOnePicture()
    {
        List<bool> set = [];
        _slow.Terminal.Writing += () => set.Add(_slow.Clock.IsSet);
        await using var waiting = _slow.Screen.ShowWaiting([]);
        bool before = _slow.Clock.IsSet;

        _slow.Clock.Advance(WaitingLine.Delay);

        Assert.Multiple(() =>
        {
            Assert.That(before, Is.True);
            Assert.That(set, Is.Not.Empty.And.All.False, "while it is drawn");
            Assert.That(_slow.Clock.IsSet, Is.True, "and once it is there");
        });
    }

    /// <summary>Where a row has begun or a person types, the way to the terminal draws none, whoever asks.</summary>
    [Test]
    public void ARowThatIsTaken_IsLeftAlone()
    {
        var terminal = new FakeTerminal(80);
        var way = new RichConsole(terminal, 80);

        way.Write("Half a row", ScreenColours.Plain);
        bool isOpen = way.TryShowWaiting("⠋", "Thinking");
        way.Write("\n", ScreenColours.Plain);
        way.HoldLog();
        way.TryShowWaiting("⠋", "Thinking");
        way.EndWaiting();

        Assert.Multiple(() =>
        {
            Assert.That(isOpen, Is.True, "the row may be free by the next picture");
            Assert.That(terminal.ReadRows(), Is.EqualTo(new[] { "Half a row", "" }));
        });
    }

    /// <summary>What is shown next takes its row, a text or a drawing, even when nobody let go of the wait.</summary>
    [Test]
    public void WhatIsShownNext_TakesItsRow()
    {
        var way = new RichConsole(_slow.Terminal, 80);

        way.TryShowWaiting("⠋", "Thinking");
        way.Write("A line\n", ScreenColours.Plain);
        way.TryShowWaiting("⠋", "Thinking");
        way.Draw(new CellRows("A drawing", ScreenColours.Plain));

        Assert.That(_slow.Terminal.ReadRows(), Is.EqualTo(new[] { "A line", "A drawing", "" }));
    }
}
