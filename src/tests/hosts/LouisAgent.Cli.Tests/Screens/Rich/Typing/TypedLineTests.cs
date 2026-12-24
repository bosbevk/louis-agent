using LouisAgent.Cli.Screens.Rich.Typing;

namespace LouisAgent.Cli.Tests.Screens.Rich.Typing;

/// <summary>
/// A person changes the line they are typing as they would in any other window, and no letter of it is ever cut in two.
/// </summary>
public class TypedLineTests
{
    /// <summary>Letters of more than one character: a pair, a letter with its mark, a family and a flag.</summary>
    private static readonly Dictionary<string, string> Letters = new()
    {
        ["an emoji"] = "😀",
        ["a letter and its mark"] = "e\u0301",
        ["a family"] = "👩\u200D👩\u200D👧",
        ["a flag"] = "🇿🇦"
    };

    /// <summary>The names of the letters, for a test each.</summary>
    private static IEnumerable<string> Names => Letters.Keys;

    /// <summary>A letter goes in where the cursor stands, and the next one after it.</summary>
    [Test]
    public void ALetterInTheMiddle_GoesWhereTheCursorIs()
    {
        var line = new TypedLine();

        Type(line, "ct");
        Press(line, ConsoleKey.LeftArrow);
        Type(line, "ar");

        Assert.Multiple(() =>
        {
            Assert.That(line.Text, Is.EqualTo("cart"));
            Assert.That(line.Cursor, Is.EqualTo(3));
        });
    }

    /// <summary>Home goes to the start of the line and End to its end.</summary>
    [Test]
    public void HomeAndEnd_GoToTheEnds()
    {
        var line = new TypedLine();

        Type(line, "b");
        Press(line, ConsoleKey.Home);
        Type(line, "a");
        Press(line, ConsoleKey.End);
        Type(line, "c");

        Assert.That(line.Text, Is.EqualTo("abc"));
    }

    /// <summary>Backspace takes the whole letter before the cursor, however many characters it is.</summary>
    [Test]
    public void Backspace_TakesAWholeLetter([ValueSource(nameof(Names))] string letter)
    {
        var line = new TypedLine();

        Type(line, $"a{Letters[letter]}b");
        Press(line, ConsoleKey.LeftArrow, ConsoleKey.Backspace);

        Assert.Multiple(() =>
        {
            Assert.That(line.Text, Is.EqualTo("ab"));
            Assert.That(line.Cursor, Is.EqualTo(1));
        });
    }

    /// <summary>Delete takes the whole letter after the cursor, and the cursor stays.</summary>
    [Test]
    public void Delete_TakesAWholeLetter([ValueSource(nameof(Names))] string letter)
    {
        var line = new TypedLine();

        Type(line, $"a{Letters[letter]}b");
        Press(line, ConsoleKey.Home, ConsoleKey.RightArrow, ConsoleKey.Delete);

        Assert.Multiple(() =>
        {
            Assert.That(line.Text, Is.EqualTo("ab"));
            Assert.That(line.Cursor, Is.EqualTo(1));
        });
    }

    /// <summary>The arrows step over a whole letter, so what is typed next never lands inside one.</summary>
    [Test]
    public void AnArrow_StepsOverAWholeLetter([ValueSource(nameof(Names))] string letter)
    {
        var line = new TypedLine();

        Type(line, Letters[letter]);
        Press(line, ConsoleKey.LeftArrow);
        Type(line, "<");
        Press(line, ConsoleKey.RightArrow);
        Type(line, ">");

        Assert.That(line.Text, Is.EqualTo($"<{Letters[letter]}>"));
    }

    /// <summary>Past either end there is nothing to step over or take away.</summary>
    [Test]
    public void AtAnEnd_NothingIsTakenAndTheCursorStays()
    {
        var line = new TypedLine();

        Press(line, ConsoleKey.Backspace, ConsoleKey.Delete, ConsoleKey.LeftArrow, ConsoleKey.RightArrow);
        Type(line, "ab");
        Press(line, ConsoleKey.Home, ConsoleKey.Backspace, ConsoleKey.LeftArrow);
        Type(line, "<");
        Press(line, ConsoleKey.End, ConsoleKey.Delete, ConsoleKey.RightArrow);
        Type(line, ">");

        Assert.That(line.Text, Is.EqualTo("<ab>"));
    }

    /// <summary>
    /// With Ctrl held an arrow goes a word on or back, over the spaces beside it, and a sign ends a word. The bar shows
    /// where the cursor then is.
    /// </summary>
    [TestCase("take a photo", ConsoleKey.LeftArrow, 1, "take a |photo", TestName = "Word: back over one")]
    [TestCase("take a  photo  ", ConsoleKey.LeftArrow, 2, "take |a  photo  ", TestName = "Word: back over spaces")]
    [TestCase("src/docs/a.md", ConsoleKey.LeftArrow, 1, "src/docs/a.|md", TestName = "Word: back to a sign")]
    [TestCase("src/docs/a.md", ConsoleKey.LeftArrow, 2, "src/docs/a|.md", TestName = "Word: back over a sign")]
    [TestCase("日本 😀😀", ConsoleKey.LeftArrow, 1, "日本 |😀😀", TestName = "Word: back over emoji")]
    [TestCase("   ", ConsoleKey.LeftArrow, 1, "|   ", TestName = "Word: back where there is none")]
    [TestCase("take  a photo", ConsoleKey.RightArrow, 1, "take  |a photo", TestName = "Word: on over spaces")]
    [TestCase("ab.md", ConsoleKey.RightArrow, 1, "ab|.md", TestName = "Word: on to a sign")]
    [TestCase("  ab", ConsoleKey.RightArrow, 1, "  |ab", TestName = "Word: on from a space")]
    [TestCase("ab", ConsoleKey.RightArrow, 1, "ab|", TestName = "Word: on to the end")]
    public void AnArrowWithCtrl_GoesAWord(string text, ConsoleKey arrow, int times, string shown)
    {
        var line = new TypedLine();

        Type(line, text);
        if (arrow is ConsoleKey.RightArrow) Press(line, ConsoleKey.Home);
        for (int time = 0; time < times; time++) PressWithCtrl(line, arrow);

        Assert.That(line.Text.Insert(line.Cursor, "|"), Is.EqualTo(shown));
    }

    /// <summary>
    /// With Ctrl held, Backspace takes the word before the cursor, Home all before it and End all after it.
    /// </summary>
    [TestCase(ConsoleKey.Backspace, "take |photo", TestName = "Ctrl: Backspace")]
    [TestCase(ConsoleKey.Home, "|photo", TestName = "Ctrl: Home")]
    [TestCase(ConsoleKey.End, "take a |", TestName = "Ctrl: End")]
    public void AKeyWithCtrl_TakesMoreAway(ConsoleKey key, string shown)
    {
        var line = new TypedLine();

        Type(line, "take a photo");
        PressWithCtrl(line, ConsoleKey.LeftArrow);
        PressWithCtrl(line, key);

        Assert.That(line.Text.Insert(line.Cursor, "|"), Is.EqualTo(shown));
    }

    /// <summary>With Ctrl held and nothing typed, or nothing on that side, nothing happens.</summary>
    [Test]
    public void AKeyWithCtrl_FindsNothingAtAnEnd()
    {
        ConsoleKey[] back = [ConsoleKey.LeftArrow, ConsoleKey.Backspace, ConsoleKey.Home];
        ConsoleKey[] on = [ConsoleKey.RightArrow, ConsoleKey.End];
        var line = new TypedLine();

        foreach (var key in back.Concat(on)) PressWithCtrl(line, key);
        Type(line, "ab cd");
        Press(line, ConsoleKey.Home);
        foreach (var key in back) PressWithCtrl(line, key);
        Press(line, ConsoleKey.End);
        foreach (var key in on) PressWithCtrl(line, key);

        Assert.That(line.Text.Insert(line.Cursor, "|"), Is.EqualTo("ab cd|"));
    }

    /// <summary>
    /// Half an emoji shows nothing until its other half comes, and one whose other half never comes is left out.
    /// </summary>
    [Test]
    public void HalfAnEmoji_WaitsForItsOtherHalf()
    {
        const char first = '\uD83D', second = '\uDE00';
        var line = new TypedLine();

        Press(line, first);
        string afterOne = line.Text;
        Press(line, second);
        string afterBoth = line.Text;
        // A first half with a letter after it, a first half with an arrow after it, and two second halves alone.
        Press(line, first, 'a', second, first);
        Press(line, ConsoleKey.End);
        Press(line, second, 'b');

        Assert.Multiple(() =>
        {
            Assert.That(afterOne, Is.Empty);
            Assert.That(afterBoth, Is.EqualTo("😀"));
            Assert.That(line.Text, Is.EqualTo("😀ab"));
        });
    }

    /// <summary>
    /// What was typed is the character the key brings, whatever key a terminal says it was and whatever is held down.
    /// </summary>
    [TestCase('%', ConsoleKey.LeftArrow, false, TestName = "Typed: a sign that comes as an arrow")]
    [TestCase('–', (ConsoleKey)18, false, TestName = "Typed: a pasted sign that no key has")]
    [TestCase('@', ConsoleKey.Q, true, TestName = "Typed: a sign with AltGr, which is Ctrl and Alt")]
    [TestCase('\t', ConsoleKey.Tab, false, TestName = "Typed: a tab")]
    public void ACharacter_IsTypedWhateverItsKey(char typed, ConsoleKey key, bool isAltGr)
    {
        var line = new TypedLine();

        Type(line, "ab");
        Press(line, ConsoleKey.LeftArrow);
        line.Press(new ConsoleKeyInfo(typed, key, shift: false, alt: isAltGr, control: isAltGr));

        Assert.That(line.Text, Is.EqualTo($"a{typed}b"));
    }

    /// <summary>A key that means nothing here leaves the text and the cursor as they are.</summary>
    [TestCase('\0', ConsoleKey.F7, TestName = "No meaning: F7")]
    [TestCase('\0', ConsoleKey.Insert, TestName = "No meaning: Insert")]
    [TestCase('\0', ConsoleKey.Oem7, TestName = "No meaning: a dead key before its letter")]
    [TestCase('\u0001', ConsoleKey.A, TestName = "No meaning: Ctrl+A")]
    public void AKeyWithNoMeaning_ChangesNothing(char typed, ConsoleKey key)
    {
        var line = new TypedLine();

        Type(line, "ab");
        Press(line, ConsoleKey.LeftArrow);
        line.Press(new ConsoleKeyInfo(typed, key, shift: false, alt: false, control: false));

        Assert.Multiple(() =>
        {
            Assert.That(line.Text, Is.EqualTo("ab"));
            Assert.That(line.Cursor, Is.EqualTo(1));
            Assert.That(line.IsFinished, Is.False);
        });
    }

    /// <summary>Escape clears the line, a pasted one too, and the next letter starts a new one.</summary>
    [TestCase('\e', ConsoleKey.Escape, TestName = "Escape: the key")]
    [TestCase('\e', ConsoleKey.Oem4, TestName = "Escape: its character from another key")]
    public void Escape_ClearsTheLine(char typed, ConsoleKey key)
    {
        var line = new TypedLine();

        Type(line, "wrong");
        line.Press(new ConsoleKeyInfo(typed, key, shift: false, alt: false, control: false));
        string cleared = line.Text;
        Type(line, "ok");

        Assert.Multiple(() =>
        {
            Assert.That(cleared, Is.Empty);
            Assert.That(line.Text, Is.EqualTo("ok"));
        });
    }

    /// <summary>
    /// Enter finishes the line with all of it, wherever the cursor stands. A pasted line break is an Enter too.
    /// </summary>
    [TestCase('\r', ConsoleKey.Enter, TestName = "Enter: the key")]
    [TestCase('\n', ConsoleKey.Enter, TestName = "Enter: a line feed")]
    [TestCase('\n', ConsoleKey.J, TestName = "Enter: a line feed that comes as Ctrl+J")]
    public void Enter_FinishesTheWholeLine(char typed, ConsoleKey key)
    {
        var line = new TypedLine();

        Type(line, "take a photo");
        Press(line, ConsoleKey.Home);
        bool isFinishedBefore = line.IsFinished;
        line.Press(new ConsoleKeyInfo(typed, key, shift: false, alt: false, control: false));

        Assert.Multiple(() =>
        {
            Assert.That(isFinishedBefore, Is.False);
            Assert.That(line.IsFinished, Is.True);
            Assert.That(line.Text, Is.EqualTo("take a photo"));
        });
    }

    /// <summary>
    /// Up goes back through the messages and Down forward again, to what was half typed when the first Up came.
    /// </summary>
    [Test]
    public void UpAndDown_WalkTheMessages_AndGiveTheDraftBack()
    {
        var history = new LineHistory();
        Send(history, "one");
        Send(history, "two");
        var line = new TypedLine { History = history };

        Type(line, "thr");
        // The third Up finds nothing older, and the third Down nothing newer.
        ConsoleKey[] keys =
        [
            ConsoleKey.UpArrow, ConsoleKey.UpArrow, ConsoleKey.UpArrow,
            ConsoleKey.DownArrow, ConsoleKey.DownArrow, ConsoleKey.DownArrow
        ];
        string[] shown = [.. keys.Select(key => PressAndRead(line, key))];
        Type(line, "ee");

        Assert.Multiple(() =>
        {
            Assert.That(shown, Is.EqualTo(new[] { "two", "one", "one", "two", "thr", "thr" }));
            Assert.That(line.Text, Is.EqualTo("three"));
        });
    }

    /// <summary>Escape clears a message that was brought back, and Down still gives the half-typed text back.</summary>
    [Test]
    public void EscapeOnAnOldMessage_KeepsTheDraft()
    {
        var history = new LineHistory();
        Send(history, "one");
        var line = new TypedLine { History = history };

        Type(line, "tw");
        Press(line, ConsoleKey.UpArrow, ConsoleKey.Escape);
        string cleared = line.Text;
        Press(line, ConsoleKey.DownArrow);

        Assert.Multiple(() =>
        {
            Assert.That(cleared, Is.Empty);
            Assert.That(line.Text, Is.EqualTo("tw"));
        });
    }

    /// <summary>An old message that is changed and sent is a new one, and the old one stays as it was.</summary>
    [Test]
    public void AnOldMessageSentWithAChange_IsANewOne()
    {
        var history = new LineHistory();
        Send(history, "one photo");
        var line = new TypedLine { History = history };

        Press(line, ConsoleKey.UpArrow);
        Type(line, "s");
        Press(line, ConsoleKey.Enter);

        Assert.That(new[] { history.Find(1), history.Find(2) }, Is.EqualTo(new[] { "one photos", "one photo" }));
    }

    /// <summary>
    /// The answer to a question has no history. Up brings no message into it, and the answer is never brought back.
    /// </summary>
    [Test]
    public void AnAnswer_IsNotKept_AndBringsNothingBack()
    {
        var history = new LineHistory();
        Send(history, "pay him");
        var answer = new TypedLine();

        string broughtBack = PressAndRead(answer, ConsoleKey.UpArrow);
        Type(answer, "y");
        Press(answer, ConsoleKey.Enter);
        string nextAnswer = PressAndRead(new TypedLine(), ConsoleKey.UpArrow);

        Assert.Multiple(() =>
        {
            Assert.That(broughtBack, Is.Empty);
            Assert.That(answer.Text, Is.EqualTo("y"));
            Assert.That(nextAnswer, Is.Empty);
            Assert.That(history.Find(1), Is.EqualTo("pay him"));
        });
    }

    /// <summary>
    /// Ctrl+D on an empty line says that no line comes any more, and so does Ctrl+Z with Enter right after it. Anywhere
    /// else neither does anything.
    /// </summary>
    [TestCase("\u0004", true, true, TestName = "End: Ctrl+D")]
    [TestCase("a\b\u0004", true, true, TestName = "End: Ctrl+D on a line that is empty again")]
    [TestCase("a\u0004", false, false, TestName = "End: not Ctrl+D after a letter")]
    [TestCase("\u001A\r", true, true, TestName = "End: Ctrl+Z and Enter")]
    [TestCase("\u001A", false, false, TestName = "End: not Ctrl+Z alone")]
    [TestCase("a\u001A\r", true, false, TestName = "End: not Ctrl+Z after a letter")]
    [TestCase("\u001Aa\b\r", true, false, TestName = "End: not Ctrl+Z with keys before the Enter")]
    [TestCase("\r", true, false, TestName = "End: not Enter alone")]
    public void TheInputEnds_OnlyFromAnEmptyLine(string typed, bool isFinished, bool isEnd)
    {
        var line = new TypedLine();

        foreach (char character in typed)
            line.Press(new ConsoleKeyInfo(character, character is '\b' ? ConsoleKey.Backspace : default, shift: false,
                alt: false, control: character is '\u0004' or '\u001A'));

        Assert.Multiple(() =>
        {
            Assert.That(line.IsFinished, Is.EqualTo(isFinished));
            Assert.That(line.IsEndOfInput, Is.EqualTo(isEnd));
        });
    }

    /// <summary>Types the message and sends it.</summary>
    private static void Send(LineHistory history, string message)
    {
        var line = new TypedLine { History = history };
        Type(line, message);
        Press(line, ConsoleKey.Enter);
    }

    /// <summary>Types the text as a terminal hands it over, each character a key of its own.</summary>
    private static void Type(TypedLine line, string text) => Press(line, text.ToCharArray());

    /// <summary>Presses a key for each character.</summary>
    private static void Press(TypedLine line, params char[] typed)
    {
        foreach (char character in typed)
            line.Press(new ConsoleKeyInfo(character, default, shift: false, alt: false, control: false));
    }

    /// <summary>Presses keys that type no letter, one after the other.</summary>
    private static void Press(TypedLine line, params ConsoleKey[] keys)
    {
        foreach (var key in keys)
            line.Press(new ConsoleKeyInfo(FindCharacter(key), key, shift: false, alt: false, control: false));
    }

    /// <summary>Presses the key while Ctrl is held.</summary>
    private static void PressWithCtrl(TypedLine line, ConsoleKey key)
    {
        char typed = key is ConsoleKey.Backspace ? '\u007F' : '\0';
        line.Press(new ConsoleKeyInfo(typed, key, shift: false, alt: false, control: true));
    }

    /// <summary>Presses the key and reads what the line is then.</summary>
    private static string PressAndRead(TypedLine line, ConsoleKey key)
    {
        Press(line, key);
        return line.Text;
    }

    /// <summary>The character a terminal sends with the key; most of them have none.</summary>
    private static char FindCharacter(ConsoleKey key) => key switch
    {
        ConsoleKey.Enter => '\r',
        ConsoleKey.Escape => '\e',
        ConsoleKey.Backspace => '\b',
        _ => '\0'
    };
}
