using LouisAgent.Cli.Messages.Holes;
using LouisAgent.Cli.Screens;
using LouisAgent.Cli.Screens.Rich;
using LouisAgent.Cli.Screens.Rich.LastRow;
using LouisAgent.Cli.Tests.Terminal;
using LouisAgent.Cli.Tests.Terminal.Keys;

namespace LouisAgent.Cli.Tests.Screens.Rich.LastRow;

/// <summary>
/// The one line a program keeps at the bottom stands under whatever stands there, and goes where that goes. A bar in
/// the rows shows the cursor.
/// </summary>
[NonParallelizable]
public class BottomLineTests
{
    /// <summary>What stands before a message.</summary>
    private const string You = "You: ";

    /// <summary>What a program keeps at the bottom.</summary>
    private const string Total = "total: 4";

    /// <summary>
    /// Under a line of several rows with the cursor in the middle of them it stands last, the cursor stays where it was,
    /// and Enter takes it away.
    /// </summary>
    [Test]
    public void ABottomLine_StaysUnderWhatIsTyped()
    {
        using var opened = Open(width: 20);
        const string text = "take a photo of the gate and the garden";
        opened.Way.TrySetBottomLine(Total);

        opened.Way.TryShowTyped(Rows(text, text.IndexOf("gate", StringComparison.Ordinal)));
        var first = opened.Terminal.ReadRowsWithCursor();
        opened.Way.TryShowTyped(Rows(text, 0));
        var moved = opened.Terminal.ReadRowsWithCursor();
        opened.Way.Write("\n", ScreenColours.Plain);

        Assert.Multiple(() =>
        {
            Assert.That(first,
                Is.EqualTo(new[] { "You: take a photo o", "f the |gate and the ", "garden", Total }));
            Assert.That(moved,
                Is.EqualTo(new[] { "You: |take a photo o", "f the gate and the ", "garden", Total }));
            Assert.That(opened.Terminal.ReadRows(),
                Is.EqualTo(new[] { "You: take a photo of", " the gate and the ga", "rden", "" }));
        });
    }

    /// <summary>
    /// The sign that turns has it under it too, a new one is drawn while it turns, and the end of the wait takes both.
    /// </summary>
    [Test]
    public void UnderTheSignThatTurns_ItStays_UntilTheWaitEnds()
    {
        using var opened = Open();
        opened.Way.TrySetBottomLine(Total);

        opened.Way.TryShowWaiting("-", "Thinking");
        opened.Way.TryShowWaiting("+", "Thinking");
        var turning = opened.Terminal.ReadRows();
        opened.Way.TrySetBottomLine("total: 5");
        var renewed = opened.Terminal.ReadRows();
        opened.Way.EndWaiting();

        Assert.Multiple(() =>
        {
            Assert.That(turning, Is.EqualTo(new[] { "+ Thinking", Total }));
            Assert.That(renewed, Is.EqualTo(new[] { "+ Thinking", "total: 5" }));
            Assert.That(opened.Terminal.ReadRows(), Is.EqualTo(new[] { "" }));
        });
    }

    /// <summary>A program's line and the log come above what is typed, and the bottom line stays last.</summary>
    [Test]
    public void ALineToldWhileSomebodyTypes_ComesAbove_AndTheBottomLineStaysLast()
    {
        using var opened = Open();
        opened.OpenChat();
        opened.Way.TrySetBottomLine(Total);
        opened.Way.TryShowTyped(Rows("hi", 1));

        opened.OwnLines.TryShow("The gate is open");
        LoggedScreen.Log("[INFO] one");

        Assert.That(opened.Terminal.ReadRowsWithCursor(),
            Is.EqualTo(new[] { "* The gate is open", "[INFO] one", "You: h|i", Total }));
    }

    /// <summary>
    /// It stands under an empty prompt before any key, and after a paste of two lines and a command's reply there is
    /// still only the one under the newest prompt.
    /// </summary>
    [Test]
    public async Task AfterAPasteAndACommandsReply_ItStandsUnderTheNewPromptAlone()
    {
        using var keys = new FakeKeys();
        using var opened = new LoggedScreen(keys: keys);
        opened.OpenChat();
        opened.Way.TrySetBottomLine(Total);

        opened.Screen.AskForMessage();
        var reading = Read(opened);
        keys.WaitUntilAsked();
        var asked = opened.Terminal.ReadRowsWithCursor();
        keys.Press("/help\rtwo");
        await reading;
        opened.Screen.ShowNotice(ChatNotice.CommandReply, "exit ends the chat");
        opened.Screen.AskForMessage();
        reading = Read(opened);
        keys.WaitUntilAsked();
        LoggedScreen.Log("!");
        var pasted = opened.Terminal.ReadRows();
        keys.Press("\r");
        await reading;

        Assert.Multiple(() =>
        {
            Assert.That(asked, Is.EqualTo(new[] { "You: |", Total }));
            Assert.That(pasted,
                Is.EqualTo(new[] { "You: /help", "", "exit ends the chat", "", "!", "You: two", Total }));
            Assert.That(opened.Terminal.ReadRows(),
                Is.EqualTo(new[] { "You: /help", "", "exit ends the chat", "", "!", "You: two", "" }));
        });
    }

    /// <summary>
    /// A program gets a yes only while a chat is open, an empty text takes the line away, and no text at all is its
    /// own mistake.
    /// </summary>
    [Test]
    public void TheProgramsCall_TakesItWhileAChatIsOpen()
    {
        using var opened = Open();
        bool isTakenBefore = opened.OwnLines.TrySetBottomLine(Total);
        opened.OpenChat();
        opened.Way.TryShowTyped(Rows("hi", 2));

        bool isTaken = opened.OwnLines.TrySetBottomLine(Total);
        var shown = opened.Terminal.ReadRows();
        opened.OwnLines.TrySetBottomLine("");
        var taken = opened.Terminal.ReadRows();
        opened.Screen.Dispose();

        Assert.Multiple(() =>
        {
            Assert.That(isTakenBefore, Is.False);
            Assert.That(isTaken, Is.True);
            Assert.That(shown, Is.EqualTo(new[] { "You: hi", Total }));
            Assert.That(taken, Is.EqualTo(new[] { "You: hi" }));
            Assert.That(opened.OwnLines.TrySetBottomLine(Total), Is.False);
            Assert.That(() => opened.OwnLines.TrySetBottomLine(null!), Throws.ArgumentNullException);
        });
    }

    /// <summary>
    /// Line breaks, a tab and codes that would drive the terminal are written as their codes, on the one row.
    /// </summary>
    [Test]
    public void WhateverTheTextHolds_ItStaysOneRow_AndDrivesNothing()
    {
        using var opened = Open();
        opened.OpenChat();
        opened.Way.TryShowTyped(Rows("hi", 2));

        opened.OwnLines.TrySetBottomLine("a\u001B[2Jb\r\nc\td\u202E");

        Assert.That(opened.Terminal.UnknownCodes, Is.Empty);
        Assert.That(opened.Terminal.ReadRows(), Is.EqualTo(new[] { "You: hi", @"a\u001B[2Jb\r\nc\td\u202E" }));
    }

    /// <summary>One that doesn't fit is left out whole, never cut, and comes back with the room for it.</summary>
    [Test]
    public void InANarrowerWindow_ItIsLeftOutWhole_AndComesBack()
    {
        using var opened = Open(width: 20);
        opened.Way.TrySetBottomLine(Total);
        opened.Way.TryShowTyped(Rows("hi", 2));

        // As wide as the text, and the last cell of a row stays free.
        opened.Resize(Total.Length);
        opened.Way.TryShowTyped(Rows("hi", 2));
        var narrow = opened.Terminal.ReadRows();
        opened.Resize(Total.Length + 1);
        opened.Way.TryShowTyped(Rows("hi", 2));

        Assert.Multiple(() =>
        {
            Assert.That(narrow, Is.EqualTo(new[] { "You: hi" }));
            Assert.That(opened.Terminal.ReadRows(), Is.EqualTo(new[] { "You: hi", Total }));
        });
    }

    /// <summary>
    /// A long line gives up a row for it, so nothing scrolls out of reach, and a window of two rows has none.
    /// </summary>
    [TestCase(4, new[] { "tuvwxyz0", "123|", Total })]
    [TestCase(2, new[] { "123|" })]
    public void InALowWindow_ALongLineMakesRoomForIt(int height, string[] rows)
    {
        using var opened = Open(width: 9, height: height);
        const string text = "abcdefghijklmnopqrstuvwxyz0123";
        opened.Way.TrySetBottomLine(Total);

        opened.Way.TryShowTyped(Rows(text, text.Length));

        Assert.That(opened.Terminal.ReadRowsWithCursor(), Is.EqualTo(rows));
    }

    /// <summary>
    /// While a question waits for a yes it stays as it was, whatever the program gives, and the newest one stands under
    /// the next prompt.
    /// </summary>
    [Test]
    public async Task WhileAQuestionWaits_ItIsNotRenewed()
    {
        const string answers = "  Pay? [y] yes, [a] yes for this chat, [n] no: ";
        using var keys = new FakeKeys();
        using var opened = new LoggedScreen(keys: keys);
        opened.OpenChat();
        opened.OwnLines.TrySetBottomLine(Total);
        opened.Screen.ShowQuestion(new AskToRunHoles("Pay", "amount=5"), isAskedEachTime: false);
        var reading = Read(opened);
        keys.WaitUntilAsked();

        bool isTaken = opened.OwnLines.TrySetBottomLine("total: 5");
        var waiting = opened.Terminal.ReadRows().TakeLast(2).ToArray();
        keys.Press("y");
        keys.WaitUntilAsked();
        var answering = opened.Terminal.ReadRows().TakeLast(2).ToArray();
        keys.Press("\r");
        await reading;
        opened.Screen.AskForMessage();
        reading = Read(opened);
        keys.WaitUntilAsked();
        var next = opened.Terminal.ReadRows().TakeLast(2).ToArray();
        keys.Press("\r");
        await reading;

        Assert.Multiple(() =>
        {
            Assert.That(isTaken, Is.True);
            Assert.That(waiting, Is.EqualTo(new[] { answers, Total }));
            Assert.That(answering, Is.EqualTo(new[] { $"{answers}y", Total }));
            Assert.That(next, Is.EqualTo(new[] { "You: ", "total: 5" }));
        });
    }

    /// <summary>A screen that closes takes it away, and leaves what was typed and what waited.</summary>
    [Test]
    public void AsTheScreenCloses_ItGoes()
    {
        using var opened = Open();
        opened.OpenChat();
        opened.Way.TrySetBottomLine(Total);
        opened.Way.HoldLog();
        opened.Way.TryShowTyped(Rows("hi", 0));
        opened.OwnLines.TryShow("The gate is open");

        opened.Screen.Dispose();

        Assert.That(opened.Terminal.ReadRows(), Is.EqualTo(new[] { "You: hi", "* The gate is open", "" }));
    }

    /// <summary>Has the program read a line on a thread of its own.</summary>
    private static Task<string?> Read(LoggedScreen opened) =>
        Task.Run(opened.Lines!.ReadLine).WaitAsync(FakeKeys.Patience);

    /// <summary>A screen a person types on.</summary>
    private static LoggedScreen Open(int width = 80, int height = 24) => new(width, isTypedOn: true, height: height);

    /// <summary>The line for a message with this text and the cursor there.</summary>
    private static TypedRows Rows(string text, int cursor) => new(You, ScreenColours.Accent, text, cursor);
}
