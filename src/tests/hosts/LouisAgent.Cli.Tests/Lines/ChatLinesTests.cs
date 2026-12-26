using System.Text;
using LouisAgent.Cli.Lines;
using LouisAgent.Cli.Messages.Holes;
using LouisAgent.Cli.Screens.Rich;
using LouisAgent.Cli.Tests.Terminal;
using LouisAgent.Cli.Tests.Terminal.Keys;

namespace LouisAgent.Cli.Tests.Lines;

/// <summary>
/// A program's line in the chat in colour: above what a person types, never in a question or a row that is open, and
/// replaced for as long as it waits.
/// </summary>
[NonParallelizable]
public class ChatLinesTests
{
    /// <summary>What most tests show first.</summary>
    private const string Open = "The gate is open";

    /// <summary>What they put in its place.</summary>
    private const string Closed = "The gate is closed";

    /// <summary>The first as a person reads it.</summary>
    private const string OpenRow = $"* {Open}";

    /// <summary>The other as a person reads it.</summary>
    private const string ClosedRow = $"* {Closed}";

    /// <summary>The line a call to pay 5 is answered on.</summary>
    private const string Answers = "  Pay? [y] yes, [a] yes for this chat, [n] no: ";

    /// <summary>Text that hides what comes after it, where a terminal obeys it.</summary>
    private const string Hiding = "one\u001B[8mtwo";

    /// <summary>The same as a person may read it.</summary>
    private const string Shown = @"* one\u001B[8mtwo";

    /// <summary>
    /// A line stands above a half-typed message at once, and leaves the text and its cursor as they were. It waits no
    /// longer then, so it can't be replaced, and trying writes nothing.
    /// </summary>
    [Test]
    public async Task AboveAHalfTypedMessage_ItShowsAtOnce_AndCantBeReplaced()
    {
        using var keys = new FakeKeys();
        using var opened = OpenChat(keys);
        opened.Screen.AskForMessage();
        var reading = Read(opened);
        keys.Press("helo");
        keys.Press(ConsoleKey.LeftArrow);
        keys.WaitUntilAsked();

        bool isTaken = opened.OwnLines.TryShow(Open, out var line);
        var shown = opened.Terminal.ReadRowsWithCursor();
        bool isReplaced = line!.TryReplace(Closed);
        var after = opened.Terminal.ReadRowsWithCursor();
        keys.Press("l\r");
        string? typed = await reading;

        Assert.Multiple(() =>
        {
            Assert.That(isTaken, Is.True);
            Assert.That(shown, Is.EqualTo(new[] { OpenRow, "You: hel|o" }));
            Assert.That(isReplaced, Is.False);
            Assert.That(after, Is.EqualTo(shown));
            Assert.That(typed, Is.EqualTo("hello"));
            Assert.That(opened.Terminal.ReadRows(), Is.EqualTo(new[] { OpenRow, "You: hello", "" }));
        });
    }

    /// <summary>
    /// At a question a line waits for the answer, also while that is half typed, and ten new texts for it are one line
    /// with the last of them.
    /// </summary>
    [Test]
    public async Task TenReplacementsAtAQuestion_AreOneLine_AfterTheAnswer()
    {
        using var keys = new FakeKeys();
        using var opened = OpenChat(keys);
        opened.Screen.ShowQuestion(new AskToRunHoles("Pay", "amount=5"), isAskedEachTime: false);
        var reading = Read(opened);
        keys.Press("y");
        keys.WaitUntilAsked();
        var before = opened.Terminal.ReadRows();

        opened.OwnLines.TryShow("Opened 0 times", out var line);
        bool[] replaced = [.. Enumerable.Range(1, 10).Select(time => line!.TryReplace($"Opened {time} times"))];
        var waiting = opened.Terminal.ReadRows();
        keys.Press("\r");
        await reading;
        opened.Screen.ShowCall(new ToolCallStatusHoles("Pay", "amount=5"));

        Assert.Multiple(() =>
        {
            Assert.That(replaced, Is.All.True);
            Assert.That(waiting, Is.EqualTo(before), "nothing comes between the call and the yes");
            Assert.That(opened.Terminal.ReadRows().SkipWhile(row => !row.StartsWith(Answers, StringComparison.Ordinal)),
                Is.EqualTo(new[] { $"{Answers}y", "* Opened 10 times", "  > Pay amount=5", "" }));
        });
    }

    /// <summary>In the middle of an answer's row it waits for the row to end, and can be replaced till then.</summary>
    [Test]
    public void InAnOpenRow_ItWaits_AndCanBeReplaced()
    {
        using var opened = OpenChat();
        opened.Screen.ShowAnswer("Half a");

        opened.OwnLines.TryShow(Open, out var line);
        bool isReplaced = line!.TryReplace(Closed);
        opened.Screen.ShowAnswer(" row\nand more");

        Assert.Multiple(() =>
        {
            Assert.That(isReplaced, Is.True);
            Assert.That(opened.Terminal.ReadRows(), Is.EqualTo(new[] { "Half a row", ClosedRow, "and more" }));
        });
    }

    /// <summary>
    /// Where the lines don't come through the chat's own reader, only the person's Enter ends the row they type on, so
    /// it waits for that at the prompt too.
    /// </summary>
    [Test]
    public void WhereTheTerminalTakesTheKeys_ItWaitsAtThePrompt_AndCanBeReplaced()
    {
        using var opened = OpenChat();
        opened.Screen.AskForMessage();

        opened.OwnLines.TryShow(Open, out var line);
        bool isReplaced = line!.TryReplace(Closed);
        var waiting = opened.Terminal.ReadRows();
        foreach (char key in "hi\n") opened.Terminal.Echo(key);
        opened.Screen.StartReply();

        Assert.Multiple(() =>
        {
            Assert.That(isReplaced, Is.True);
            Assert.That(waiting, Is.EqualTo(new[] { "You: " }));
            Assert.That(opened.Terminal.ReadRows(), Is.EqualTo(new[] { "You: hi", ClosedRow, "", "Assistant", "" }));
        });
    }

    /// <summary>
    /// The log and the program's lines come out in the order they came. A replaced one comes last, and the others stay.
    /// </summary>
    [Test]
    public void WithTheLog_TheyComeInOrder()
    {
        using var opened = OpenChat();
        opened.Screen.AskForMessage();

        opened.OwnLines.TryShow(Open, out var gate);
        opened.OwnLines.TryShow("The alarm is on");
        LoggedScreen.Log("[INFO] in between");
        gate!.TryReplace(Closed);
        opened.Terminal.Echo('\n');
        opened.Screen.StartReply();

        Assert.That(opened.Terminal.ReadRows().Skip(1).Take(3),
            Is.EqualTo(new[] { "* The alarm is on", "[INFO] in between", ClosedRow }));
    }

    /// <summary>With no chat open yet, or none any more, a line is refused and never written.</summary>
    [Test]
    public void WithNoChatOpen_ItSaysNo_AndWritesNothing()
    {
        using var opened = new LoggedScreen();

        bool isTakenBefore = opened.OwnLines.TryShow("too early", out var early);
        opened.OpenChat();
        opened.OwnLines.TryShow(Open);
        opened.Screen.Dispose();
        bool isTakenAfter = opened.OwnLines.TryShow("too late", out var late);

        Assert.Multiple(() =>
        {
            Assert.That(isTakenBefore, Is.False);
            Assert.That(early, Is.Null);
            Assert.That(isTakenAfter, Is.False);
            Assert.That(late, Is.Null);
            Assert.That(opened.OwnLines.TryShow("too late"), Is.False);
            Assert.That(opened.Terminal.ReadRows(), Is.EqualTo(new[] { OpenRow, "" }));
            Assert.That(opened.Errors, Is.Empty);
        });
    }

    /// <summary>A line that waits as the chat closes comes out with the log, and can't be replaced after.</summary>
    [Test]
    public void AsTheChatCloses_WhatWaitsComesOut()
    {
        using var opened = OpenChat();
        opened.Screen.AskForMessage();
        opened.OwnLines.TryShow(Open, out var line);
        LoggedScreen.Log("[INFO] one");

        opened.Screen.Dispose();
        bool isReplaced = line!.TryReplace(Closed);

        Assert.Multiple(() =>
        {
            Assert.That(isReplaced, Is.False);
            Assert.That(opened.Terminal.ReadRows(), Is.EqualTo(new[] { "You: ", OpenRow, "[INFO] one", "" }));
        });
    }

    /// <summary>A character that would drive the terminal is written as its code, in a new text too.</summary>
    [Test]
    public void ACharacterThatDrivesTheTerminal_IsWrittenAsItsCode([Values] bool isReplaced)
    {
        using var opened = OpenChat();
        opened.Screen.AskForMessage();

        opened.OwnLines.TryShow(isReplaced ? Open : Hiding, out var line);
        if (isReplaced) line!.TryReplace(Hiding);
        opened.Screen.Dispose();

        Assert.That(opened.Terminal.UnknownCodes, Is.Empty);
        Assert.That(opened.Terminal.ReadRows(), Is.EqualTo(new[] { "You: ", Shown, "" }));
    }

    /// <summary>
    /// A line with breaks in it is one line, so only its first row starts at the edge, and a break at its end adds no
    /// row. One with nothing in it is its mark alone.
    /// </summary>
    [Test]
    public void ALineWithBreaks_IsOneLine_AndAnEmptyOneIsItsMark()
    {
        using var opened = OpenChat();

        opened.OwnLines.TryShow("The gate:\r\n    done: paid 5\n");
        opened.OwnLines.TryShow("");
        opened.OwnLines.TryShow(Open);

        Assert.That(opened.Terminal.ReadRows(),
            Is.EqualTo(new[] { "* The gate:", "          done: paid 5", "* ", OpenRow, "" }));
    }

    /// <summary>
    /// No text at all is a mistake in the program, and is said at once, with a chat open or not. The line it was for
    /// stays as it was.
    /// </summary>
    [Test]
    public void NoTextAtAll_IsRefusedLoudly()
    {
        using var opened = new LoggedScreen();
        var lines = opened.OwnLines;
        Assert.That(() => lines.TryShow(null!), Throws.ArgumentNullException, "no chat is open");

        opened.OpenChat();
        opened.Screen.AskForMessage();
        lines.TryShow(Open, out var line);

        Assert.Multiple(() =>
        {
            Assert.That(() => lines.TryShow(null!, out _), Throws.ArgumentNullException);
            Assert.That(() => line!.TryReplace(null!), Throws.ArgumentNullException);
        });
        opened.Screen.Dispose();
        Assert.That(opened.Terminal.ReadRows(), Is.EqualTo(new[] { "You: ", OpenRow, "" }));
    }

    /// <summary>Whatever is wrong with the terminal, whoever has something to say goes on.</summary>
    [Test]
    public void ATerminalThatIsGone_BreaksNothing([Values] bool isDisposed)
    {
        Exception failure = isDisposed ? new ObjectDisposedException("screen") : new IOException("gone");
        var lines = new ChatLines();
        lines.Open(new RichConsole(new BrokenWriter(failure), 80));

        Assert.That(() => lines.TryShow(Open), Throws.Nothing);
    }

    /// <summary>A screen with a chat open on it, whose keys the chat takes itself when it is given some.</summary>
    private static LoggedScreen OpenChat(FakeKeys? keys = null)
    {
        var opened = new LoggedScreen(keys: keys);
        opened.OpenChat();
        return opened;
    }

    /// <summary>Has the program read a line on a thread of its own.</summary>
    private static Task<string?> Read(LoggedScreen opened) =>
        Task.Run(opened.Lines!.ReadLine).WaitAsync(FakeKeys.Patience);

    /// <summary>A terminal nothing can be written to.</summary>
    private sealed class BrokenWriter(Exception failure) : TextWriter
    {
        /// <inheritdoc/>
        public override Encoding Encoding => Encoding.UTF8;

        /// <inheritdoc/>
        public override void Write(char value) => throw failure;

        /// <inheritdoc/>
        public override void Write(string? value) => throw failure;
    }
}
