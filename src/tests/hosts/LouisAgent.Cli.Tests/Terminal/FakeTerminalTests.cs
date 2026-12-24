namespace LouisAgent.Cli.Tests.Terminal;

/// <summary>
/// The fake terminal can be trusted: it wraps as a real one does, and it fails a test on any code it wasn't told of.
/// </summary>
public class FakeTerminalTests
{
    /// <summary>One letter more than fits starts a new row.</summary>
    [Test]
    public void ATextWiderThanTheTerminal_Wraps() =>
        Assert.That(Show(4, "abcde"), Is.EqualTo(new[] { "abcd", "e" }));

    /// <summary>A letter two cells wide takes two, and one that doesn't fit goes to the next row whole.</summary>
    [TestCase("日本語", new[] { "日本", "語" }, TestName = "Terminal: Japanese")]
    [TestCase("a日本", new[] { "a日", "本" }, TestName = "Terminal: a wide letter at the edge")]
    [TestCase("abc👍", new[] { "abc", "👍" }, TestName = "Terminal: a picture at the edge")]
    [TestCase("e\u0301e\u0301e\u0301e\u0301", new[] { "e\u0301e\u0301e\u0301e\u0301" },
        TestName = "Terminal: accents that take no cell")]
    public void ALetter_TakesTheCellsItIsWide(string text, string[] rows) =>
        Assert.That(Show(4, text), Is.EqualTo(rows));

    /// <summary>
    /// A code it wasn't told of is named, and the screen can't be read any more, even when the code only differs from a
    /// known one by a digit.
    /// </summary>
    [TestCase("\u001B[8mx", TestName = "Terminal: hidden text")]
    [TestCase("\u001B[91mx", TestName = "Terminal: a colour the chat doesn't use")]
    [TestCase("\u001B[31;8mx", TestName = "Terminal: a known colour, hidden")]
    [TestCase("\u001B[38;5;1mx", TestName = "Terminal: a colour outside the sixteen")]
    [TestCase("\u001B[2J", TestName = "Terminal: the screen cleared")]
    [TestCase("\u001B]8;;https://example.test\u001B\\x", TestName = "Terminal: a link")]
    [TestCase("\u009B8mx", TestName = "Terminal: an escape in one character")]
    [TestCase("x\by", TestName = "Terminal: a backspace")]
    [TestCase("x\ry", TestName = "Terminal: a carriage return alone")]
    [TestCase("x\u202Ey", TestName = "Terminal: a right-to-left override")]
    [TestCase("x\u2028y", TestName = "Terminal: a line separator")]
    public void ACodeItDoesntKnow_FailsTheTest(string written)
    {
        var terminal = new FakeTerminal(80);

        terminal.Write(written);

        Assert.Multiple(() =>
        {
            Assert.That(terminal.UnknownCodes, Is.Not.Empty);
            Assert.That(terminal.ReadRows, Throws.InvalidOperationException);
        });
    }

    /// <summary>
    /// The opening's own colours are known only to a terminal that shows them, and no other colour of 24 bits is.
    /// </summary>
    [TestCase(true, "\u001B[48;2;107;77;255m", true, TestName = "Terminal: violet, where it shows")]
    [TestCase(false, "\u001B[48;2;107;77;255m", false, TestName = "Terminal: violet, where it doesn't")]
    [TestCase(true, "\u001B[48;2;107;77;254m", false, TestName = "Terminal: a colour next to violet")]
    public void A24BitColour_IsKnownWhereItShows(bool showsTrueColour, string code, bool isKnown)
    {
        var terminal = new FakeTerminal(80, showsTrueColour);

        terminal.Write($"{code}x");

        Assert.That(terminal.UnknownCodes.Count == 0, Is.EqualTo(isKnown));
        if (isKnown) Assert.That(terminal.ReadLetters()[0], Is.EqualTo(new[] { ("x", code) }));
    }

    /// <summary>
    /// The row it writes on goes blank for one code alone, and only on a terminal opened for it. Half of that code, or
    /// one that blanks more or less, is unknown.
    /// </summary>
    [TestCase(true, "one\ntwo\r\u001B[0Jx", new[] { "one", "x" }, TestName = "Terminal: a row blanked")]
    [TestCase(false, "one\r\u001B[0Jx", null, TestName = "Terminal: a row blanked, where nobody waits")]
    [TestCase(true, "one\u001B[0Jx", null, TestName = "Terminal: a row blanked from the middle")]
    [TestCase(true, "one\r\u001B[Kx", null, TestName = "Terminal: the rest of a row blanked")]
    [TestCase(true, "one\r\u001B[2Jx", null, TestName = "Terminal: the screen blanked from the edge")]
    [TestCase(true, "one\rx", null, TestName = "Terminal: a carriage return alone, where rows go blank")]
    [TestCase(true, "one\r\u001B[31mx", null, TestName = "Terminal: a carriage return and a colour")]
    [TestCase(true, "one\u001B[1Ax", null, TestName = "Terminal: a row up")]
    public void ARow_GoesBlankForOneCodeAlone(bool erasesRows, string written, string[]? rows)
    {
        var terminal = new FakeTerminal(80, erasesRows: erasesRows);

        terminal.Write(written);

        Assert.That(terminal.UnknownCodes.Count == 0, Is.EqualTo(rows is not null));
        if (rows is not null) Assert.That(terminal.ReadRows(), Is.EqualTo(rows));
    }

    /// <summary>
    /// On a terminal a person types on the cursor goes back over what stands there, and what is blanked is blank to the
    /// end. The bar shows where the cursor is.
    /// </summary>
    [TestCase("one\rx", new[] { "x|ne" }, TestName = "Cursor: to the left edge")]
    [TestCase("one\ntwo\r\u001B[1Ax", new[] { "x|ne", "two" }, TestName = "Cursor: a row up")]
    [TestCase("one\ntwo\nsix\r\u001B[2Ax", new[] { "x|ne", "two", "six" }, TestName = "Cursor: two rows up")]
    [TestCase("one\ntwo\r\u001B[1A\u001B[0Jx", new[] { "x|" }, TestName = "Cursor: blank from there on")]
    [TestCase("one\rx\u001B[0J", new[] { "x|" }, TestName = "Cursor: blank from the middle of a row")]
    [TestCase("one\ntwo\r\u001B[1Aabc\nx", new[] { "abc", "x|wo" }, TestName = "Cursor: on to a row that is there")]
    [TestCase("one\r\ntwo", new[] { "one", "two|" }, TestName = "Cursor: a Windows line break")]
    [TestCase("日\r日", new[] { "日|" }, TestName = "Cursor: a wide letter over itself")]
    [TestCase("one\ntwo\u001B[1Ax", null, TestName = "Cursor: a row up from the middle of one")]
    [TestCase("one\r\u001B[1Ax", null, TestName = "Cursor: a row up from the first")]
    [TestCase("one\ntwo\r\u001B[0Ax", null, TestName = "Cursor: no rows up, which a terminal reads as one")]
    [TestCase("日\rx", null, TestName = "Cursor: half of a wide letter written over")]
    [TestCase("one\u001B[1Bx", null, TestName = "Cursor: a row down")]
    [TestCase("one\u001B[2Jx", null, TestName = "Cursor: the whole screen blanked")]
    public void TheCursor_GoesBackWhereAPersonTypes(string written, string[]? rows)
    {
        var terminal = new FakeTerminal(80, movesCursor: true);

        terminal.Write(written);

        Assert.That(terminal.UnknownCodes.Count == 0, Is.EqualTo(rows is not null));
        if (rows is not null) Assert.That(terminal.ReadRowsWithCursor(), Is.EqualTo(rows));
    }

    /// <summary>A code cut in two between writes is still read as one, a known one and an unknown one.</summary>
    [Test]
    public void ACodeCutInTwo_IsReadAsOne()
    {
        var known = new FakeTerminal(80);
        known.Write("\u001B[3");
        known.Write("6mx");
        var hidden = new FakeTerminal(80);
        hidden.Write("\u001B[");
        hidden.Write("8mx");

        Assert.Multiple(() =>
        {
            Assert.That(known.ReadRows(), Is.EqualTo(new[] { "x" }));
            Assert.That(hidden.UnknownCodes, Is.EqualTo(new[] { @"\u001B[8" }));
        });
    }

    /// <summary>A colour stays on until the terminal is told to go back to normal.</summary>
    [Test]
    public void AColourLeftOn_IsNoticed()
    {
        var left = new FakeTerminal(80);
        left.Write("\u001B[90mx\n");
        var closed = new FakeTerminal(80);
        closed.Write("\u001B[90mx\u001B[0m\n");

        Assert.Multiple(() =>
        {
            Assert.That(left.IsColoured, Is.True);
            Assert.That(closed.IsColoured, Is.False);
        });
    }

    /// <summary>What is written last and never finished is no text: a code, a picture or a carriage return.</summary>
    [Test]
    public void WhatIsNeverFinished_FailsTheTest()
    {
        // Half a picture can't be handed over by an attribute, which would replace it.
        string[] unfinished = ["x\u001B[3", $"x{"👍"[..1]}", "x\r"];

        Assert.Multiple(() =>
        {
            foreach (string written in unfinished)
            {
                var terminal = new FakeTerminal(80);
                terminal.Write(written);
                Assert.That(terminal.UnknownCodes, Has.Count.EqualTo(1), written);
            }
        });
    }

    /// <summary>A colour in the middle of a picture's pair breaks the picture, so the test hears of it.</summary>
    [Test]
    public void ACodeInsideAPicture_FailsTheTest()
    {
        var terminal = new FakeTerminal(80);

        terminal.Write("\uD83D\u001B[0m\uDC4D");

        Assert.That(terminal.UnknownCodes, Is.Not.Empty);
    }

    /// <summary>A note comes with the rows of its moment, so what is written too late isn't among them.</summary>
    [Test]
    public void WhatIsWrittenTooLate_IsNotInTheMoment()
    {
        var terminal = new FakeTerminal(80);

        terminal.Write("the question");
        terminal.Note("a line is read");
        terminal.Write("\nmore of it");
        terminal.Note("a key is taken");

        Assert.Multiple(() =>
        {
            Assert.That(terminal.Moments.Select(moment => moment.What),
                Is.EqualTo(new[] { "a line is read", "a key is taken" }));
            Assert.That(terminal.Moments[0].Rows, Is.EqualTo(new[] { "the question" }));
            Assert.That(terminal.Moments[1].Rows, Is.EqualTo(new[] { "the question", "more of it" }));
        });
    }

    /// <summary>
    /// What a person types shows on the row the chat stopped on. Without their Enter, what comes next shares that row.
    /// </summary>
    [TestCase("y\n", new[] { "Pay? y", "done" }, TestName = "Terminal: an answer and Enter")]
    [TestCase("y", new[] { "Pay? ydone" }, TestName = "Terminal: an answer with no Enter")]
    public void WhatIsTyped_ShowsAfterWhatWasWritten(string typed, string[] rows)
    {
        var terminal = new FakeTerminal(80);

        terminal.Write("Pay? ");
        foreach (char key in typed) terminal.Echo(key);
        terminal.Write("done");

        Assert.That(terminal.ReadRows(), Is.EqualTo(rows));
    }

    /// <summary>What a terminal this wide shows of the text.</summary>
    private static IReadOnlyList<string> Show(int width, string text)
    {
        var terminal = new FakeTerminal(width);
        terminal.Write(text);
        return terminal.ReadRows();
    }
}
