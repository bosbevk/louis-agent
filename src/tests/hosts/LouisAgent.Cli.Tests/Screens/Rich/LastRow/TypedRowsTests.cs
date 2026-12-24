using System.Globalization;
using LouisAgent.Cli.Screens.Rich;
using LouisAgent.Cli.Screens.Rich.LastRow;
using LouisAgent.Cli.Screens.Rich.Typing;
using LouisAgent.Cli.Tests.Terminal;

namespace LouisAgent.Cli.Tests.Screens.Rich.LastRow;

/// <summary>
/// The line a person is typing stays the last thing on the screen, whole and with the cursor where they left it,
/// whatever is written above it. A bar in the rows shows the cursor.
/// </summary>
[NonParallelizable]
public class TypedRowsTests
{
    /// <summary>What stands before a message.</summary>
    private const string You = "You: ";

    /// <summary>What stands before the answer to a call.</summary>
    private const string Pay = "  Pay? [y] yes, [n] no: ";

    /// <summary>Texts short and long, of narrow letters and wide ones, and of ones that show as codes.</summary>
    private static readonly string[] Texts =
        ["", "y", "take a photo of the gate", "日本語の写真を撮る", "a👍b👍c👍", "e\u0301e\u0301e\u0301", "a\tb\u202Ec"];

    /// <summary>A line comes to stand above what is half typed, which is finished as if nothing had happened.</summary>
    [Test]
    public void ALineAboveAHalfTypedOne_LeavesItToBeFinished()
    {
        using var opened = Open();
        var line = new TypedLine();

        Type(opened, line, "take a pho");
        LoggedScreen.Log("[INFO] The gate is open");
        var during = opened.Terminal.ReadRowsWithCursor();
        Type(opened, line, "to");
        opened.Way.Write("\n", ScreenColours.Plain);

        Assert.Multiple(() =>
        {
            Assert.That(during, Is.EqualTo(new[] { "[INFO] The gate is open", "You: take a pho|" }));
            Assert.That(opened.Terminal.ReadRows(),
                Is.EqualTo(new[] { "[INFO] The gate is open", "You: take a photo", "" }));
        });
    }

    /// <summary>The cursor stays in the middle of the text, where the next letter goes.</summary>
    [Test]
    public void ALineAboveACursorInTheMiddle_LeavesItThere()
    {
        using var opened = Open();
        var line = new TypedLine();

        Type(opened, line, "tke a photo");
        Press(opened, line, You, ConsoleKey.Home, ConsoleKey.RightArrow);
        LoggedScreen.Log("[INFO] one");
        var during = opened.Terminal.ReadRowsWithCursor();
        Type(opened, line, "a");

        Assert.Multiple(() =>
        {
            Assert.That(during, Is.EqualTo(new[] { "[INFO] one", "You: t|ke a photo" }));
            Assert.That(opened.Terminal.ReadRowsWithCursor(), Is.EqualTo(new[] { "[INFO] one", "You: ta|ke a photo" }));
        });
    }

    /// <summary>While a question waits a line is held, and comes under the answer.</summary>
    [Test]
    public void ALineAtAQuestion_WaitsForTheAnswer()
    {
        using var opened = Open();
        var line = new TypedLine();
        opened.Way.HoldLog();

        Type(opened, line, "y", Pay);
        LoggedScreen.Log("[INFO] one");
        var during = opened.Terminal.ReadRowsWithCursor();
        opened.Way.Write("\n", ScreenColours.Plain);
        var answered = opened.Terminal.ReadRows();
        opened.Way.LetLogGo();

        Assert.Multiple(() =>
        {
            Assert.That(during, Is.EqualTo(new[] { $"{Pay}y|" }));
            Assert.That(answered, Is.EqualTo(new[] { $"{Pay}y", "" }));
            Assert.That(opened.Terminal.ReadRows(), Is.EqualTo(new[] { $"{Pay}y", "[INFO] one", "" }));
        });
    }

    /// <summary>
    /// In any window and with the cursor anywhere, the rows are the whole text, none is full, the cursor stands before
    /// the letter it should, and nothing of a drawing before is left when a line comes above.
    /// </summary>
    [Test]
    public void AnyText_StandsWhole_InAnyWindow([ValueSource(nameof(Texts))] string text, [Values] bool isLogged)
    {
        List<string> wrong = [];
        // The cursor stands before a letter or at the end, never inside a letter.
        int[] cursors = [.. StringInfo.ParseCombiningCharacters(text), text.Length];
        for (int width = 3; width <= 20; width++)
            foreach (int cursor in cursors)
            {
                using var opened = Open(width, height: 100);

                opened.Way.TryShowTyped(Rows(text, text.Length));
                opened.Way.TryShowTyped(Rows(text, cursor));
                if (isLogged) LoggedScreen.Log("!");

                string[] rows = [.. opened.Terminal.ReadRowsWithCursor()];
                string typed = string.Concat(rows.Skip(isLogged ? 1 : 0));
                bool isFull = opened.Terminal.ReadRows().Any(row => FakeTerminal.CountCells(row) >= width);
                bool isLineAbove = !isLogged || rows[0] is "!";
                if (typed != $"{You}{Shown(text[..cursor])}|{Shown(text[cursor..])}" || isFull || !isLineAbove)
                    wrong.Add($"{width}, {cursor}: {string.Join('/', rows)}");
            }

        Assert.That(wrong, Is.Empty);
    }

    /// <summary>
    /// A text taller than the window shows the rows around the cursor and never more than fit, since a row that has
    /// scrolled away can't be taken off the screen. Enter leaves all of it.
    /// </summary>
    [Test]
    public void ATextTallerThanTheWindow_ShowsThePartAroundTheCursor()
    {
        using var opened = Open(width: 6, height: 4);
        var line = new TypedLine();
        const string text = "abcdefghijklmnopqrstuvwxyz0123";

        Type(opened, line, text);
        var atEnd = opened.Terminal.ReadRowsWithCursor();
        LoggedScreen.Log("!");
        Press(opened, line, You, ConsoleKey.Home);
        var atStart = opened.Terminal.ReadRowsWithCursor();
        Press(opened, line, You, [.. Enumerable.Repeat(ConsoleKey.RightArrow, 12)]);
        var inTheMiddle = opened.Terminal.ReadRowsWithCursor();
        opened.Way.Write("\n", ScreenColours.Plain);

        Assert.Multiple(() =>
        {
            Assert.That(atEnd, Is.EqualTo(new[] { "pqrst", "uvwxy", "z0123|" }));
            Assert.That(atStart, Is.EqualTo(new[] { "!", "You: ", "|abcde", "fghij" }));
            Assert.That(inTheMiddle, Is.EqualTo(new[] { "!", "fghij", "kl|mno", "pqrst" }));
            Assert.That(string.Concat(opened.Terminal.ReadRows()), Is.EqualTo($"!{You}{text}"));
        });
    }

    /// <summary>
    /// The words that ask have their colour, and what the person types has none, also before they type.
    /// </summary>
    [TestCase("")]
    [TestCase("hi")]
    public void WhatIsTyped_HasNoColour(string text)
    {
        using var opened = Open();

        opened.Way.TryShowTyped(Rows(text, 0));

        var coloured = opened.Terminal.ReadLetters()[0].Where(letter => letter.Colour != "");
        Assert.Multiple(() =>
        {
            Assert.That(string.Concat(coloured.Select(letter => letter.Letter)), Is.EqualTo(You));
            Assert.That(opened.Terminal.IsColoured, Is.False);
        });
    }

    /// <summary>
    /// When the chat has something to say while a person types, what they typed stays, with its row open, as it does
    /// where the terminal itself shows it.
    /// </summary>
    [Test]
    public void WhatTheChatSaysMeanwhile_ComesAfterWhatIsTyped()
    {
        using var opened = Open(width: 14);
        var line = new TypedLine();
        opened.Way.HoldLog();

        Type(opened, line, "y", Pay);
        Press(opened, line, Pay, ConsoleKey.Home);
        LoggedScreen.Log("[INFO] one");
        opened.Way.Write("\n[stopped]\n", ScreenColours.Warning);
        opened.Way.LetLogGo();
        // Nothing of the line is drawn again once it was left.
        LoggedScreen.Log("two");

        Assert.That(opened.Terminal.ReadRows(),
            Is.EqualTo(new[] { "  Pay? [y] yes", ", [n] no: y", "[stopped]", "[INFO] one", "two", "" }));
    }

    /// <summary>A row the chat left open is ended first, or the line would be drawn over it.</summary>
    [TestCase("Half a", new[] { "Half a", "[INFO] one", "You: hi" }, TestName = "Typed after: a row left open")]
    [TestCase("Half a\r", new[] { @"Half a\r", "[INFO] one", "You: hi" }, TestName = "Typed after: half a line break")]
    [TestCase("Whole\n", new[] { "Whole", "[INFO] one", "You: hi" }, TestName = "Typed after: a row that has ended")]
    public void ARowLeftOpen_StaysAboveTheLine(string before, string[] rows)
    {
        using var opened = Open();

        opened.Way.Write(before, ScreenColours.Plain);
        LoggedScreen.Log("[INFO] one");
        opened.Way.TryShowTyped(Rows("hi", 2));

        Assert.That(opened.Terminal.ReadRows(), Is.EqualTo(rows));
    }

    /// <summary>What turns never takes the row a person types on, and its end leaves what they typed.</summary>
    [Test]
    public void WhatTurns_NeverTakesTheLine()
    {
        using var opened = Open();

        opened.Way.TryShowWaiting("⠋", "Thinking");
        opened.Way.TryShowTyped(Rows("hi", 2));
        bool isOpen = opened.Way.TryShowWaiting("⠋", "Thinking");
        opened.Way.EndWaiting();

        Assert.Multiple(() =>
        {
            Assert.That(isOpen, Is.True);
            Assert.That(opened.Terminal.ReadRowsWithCursor(), Is.EqualTo(new[] { "You: hi|" }));
        });
    }

    /// <summary>
    /// A screen that closes leaves what was typed and lets out the log that waited under it. Nothing is drawn after.
    /// </summary>
    [Test]
    public void AScreenThatCloses_LeavesWhatWasTyped()
    {
        using var opened = Open();
        opened.Way.HoldLog();
        opened.Way.TryShowTyped(Rows("hi", 0));
        LoggedScreen.Log("[INFO] one");

        opened.Screen.Dispose();
        bool isShown = opened.Way.TryShowTyped(Rows("hi there", 0));

        Assert.Multiple(() =>
        {
            Assert.That(isShown, Is.False);
            Assert.That(opened.Terminal.ReadRows(), Is.EqualTo(new[] { "You: hi", "[INFO] one", "" }));
        });
    }

    /// <summary>
    /// When the input ends, or the chat closes under what they type, no Enter has ended that row. The chat ends it, or
    /// a shell's prompt would come right behind it, and with a line that waited it is ended only once.
    /// </summary>
    [Test]
    public void AScreenThatCloses_EndsTheRowTheyTypeOn([Values("", "hi")] string typed, [Values] bool isLineWaiting)
    {
        using var opened = Open();
        opened.OpenChat();
        opened.Way.HoldLog();
        opened.Way.TryShowTyped(Rows(typed, typed.Length));
        if (isLineWaiting) opened.OwnLines.TryShow("The gate is open");

        opened.Screen.Dispose();

        string[] expected = isLineWaiting ? [$"{You}{typed}", "* The gate is open", ""] : [$"{You}{typed}", ""];
        Assert.That(opened.Terminal.ReadRows(), Is.EqualTo(expected));
    }

    /// <summary>
    /// A drawing that breaks off, wherever it does, never takes a row of the chat's with it when the next one is drawn.
    /// </summary>
    [Test]
    public void ADrawingThatBreaksOff_NeverTakesTheChatsRows()
    {
        List<string> wrong = [];
        for (int at = 1; at < 60; at++)
        {
            using var opened = Open(width: 9);
            opened.Way.Write("one\ntwo\n", ScreenColours.Plain);
            opened.Way.TryShowTyped(Rows("abcdefghijklmnop", 9));
            int left = at;
            opened.Terminal.Writing += () =>
            {
                if (--left == 0) throw new IOException("gone");
            };

            try
            {
                opened.Way.TryShowTyped(Rows("abcdefghijklmnopq", 3));
            }
            catch (IOException)
            {
                // Half a code says nothing here: what a terminal makes of the rest isn't the chat's.
                if (opened.Terminal.UnknownCodes.Count > 0) continue;
            }

            left = 0;
            opened.Way.TryShowTyped(Rows("abcdefghijklmnopq", 3));
            string[] rows = [.. opened.Terminal.ReadRows()];
            if (!rows.Take(2).SequenceEqual(["one", "two"]) || !rows[^1].EndsWith('q'))
                wrong.Add($"{at}: {string.Join('/', rows)}");
        }

        Assert.That(wrong, Is.Empty);
    }

    /// <summary>Every write of it is under the lock, whoever draws it again.</summary>
    [Test]
    public void EveryDrawing_HoldsTheLock()
    {
        using var opened = Open();
        List<bool> held = [];
        opened.Terminal.Writing += () => held.Add(opened.Way.IsWriting);

        opened.Way.TryShowTyped(Rows("hi", 1));
        LoggedScreen.Log("[INFO] one");
        opened.Way.Write("\n", ScreenColours.Plain);

        Assert.That(held, Is.Not.Empty.And.All.True);
    }

    /// <summary>
    /// A person types while another thread logs. No message is lost or cut in two, and the line ends as they typed it.
    /// </summary>
    [Test]
    public void ALogWhileAPersonTypes_LosesNothing()
    {
        using var opened = Open(width: 40);
        var line = new TypedLine();
        const string text = "take a photo of the gate and one of the garden, and tell me what you see there";
        string[] messages = [.. Enumerable.Range(0, 100).Select(at => $"[INFO] {at}")];
        var logging = new Thread(() => Array.ForEach(messages, message => Console.Error.Write($"{message}\n")))
        {
            IsBackground = true
        };

        logging.Start();
        Type(opened, line, text);
        Assert.That(logging.Join(TimeSpan.FromSeconds(20)), Is.True);
        opened.Way.Write("\n", ScreenColours.Plain);

        string[] rows = [.. opened.Terminal.ReadRows()];
        Assert.Multiple(() =>
        {
            Assert.That(rows.Take(messages.Length), Is.EqualTo(messages));
            Assert.That(string.Concat(rows.Skip(messages.Length)), Is.EqualTo($"{You}{text}"));
        });
    }

    /// <summary>A screen a person types on.</summary>
    private static LoggedScreen Open(int width = 80, int height = 24) => new(width, isTypedOn: true, height: height);

    /// <summary>The line for a message with this text and the cursor there.</summary>
    private static TypedRows Rows(string text, int cursor) => new(You, ScreenColours.Accent, text, cursor);

    /// <summary>Types the text, with the line drawn again after each key.</summary>
    private static void Type(LoggedScreen opened, TypedLine line, string text, string prompt = You)
    {
        foreach (char typed in text)
        {
            line.Press(new ConsoleKeyInfo(typed, default, shift: false, alt: false, control: false));
            Show(opened, line, prompt);
        }
    }

    /// <summary>Presses keys that type no letter, with the line drawn again after each.</summary>
    private static void Press(LoggedScreen opened, TypedLine line, string prompt, params ConsoleKey[] keys)
    {
        foreach (var key in keys)
        {
            line.Press(new ConsoleKeyInfo('\0', key, shift: false, alt: false, control: false));
            Show(opened, line, prompt);
        }
    }

    /// <summary>Draws the line as it is now.</summary>
    private static void Show(LoggedScreen opened, TypedLine line, string prompt) =>
        opened.Way.TryShowTyped(new TypedRows(prompt, ScreenColours.Accent, line.Text, line.Cursor));

    /// <summary>
    /// What the screen shows for the text: a tab and a character that turns the text around as their codes.
    /// </summary>
    private static string Shown(string text) => text.Replace("\t", @"\t").Replace("\u202E", @"\u202E");
}
