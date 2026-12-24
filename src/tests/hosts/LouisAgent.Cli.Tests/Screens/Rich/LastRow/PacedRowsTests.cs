using LouisAgent.Cli.Screens.Rich;
using LouisAgent.Cli.Screens.Rich.LastRow;
using LouisAgent.Cli.Tests.Terminal;
using Microsoft.Extensions.Time.Testing;

namespace LouisAgent.Cli.Tests.Screens.Rich.LastRow;

/// <summary>
/// Many keys in a row, as in a paste, are drawn now and then, and nobody ever sees an old line for longer than a
/// moment: not under a message, not after Enter. A bar in the rows shows the cursor.
/// </summary>
[NonParallelizable]
public class PacedRowsTests
{
    /// <summary>What stands before a message.</summary>
    private const string You = "You: ";

    /// <summary>The time, which stands still until it is moved.</summary>
    private readonly FakeTimeProvider _clock = new();

    /// <summary>The first key shows at once, and those right after it together, a moment later.</summary>
    [Test]
    public void ManyKeysInARow_ShowTogether()
    {
        using var opened = new LoggedScreen(isTypedOn: true);
        using var rows = new PacedRows(opened.Way, _clock);

        Show(rows, "a", "ab", "abc");
        var atOnce = opened.Terminal.ReadRowsWithCursor();
        _clock.Advance(PacedRows.Pace);
        var later = opened.Terminal.ReadRowsWithCursor();
        _clock.Advance(PacedRows.Pace);
        Show(rows, "abcd");

        Assert.Multiple(() =>
        {
            Assert.That(atOnce, Is.EqualTo(new[] { "You: a|" }));
            Assert.That(later, Is.EqualTo(new[] { "You: abc|" }));
            Assert.That(opened.Terminal.ReadRowsWithCursor(), Is.EqualTo(new[] { "You: abcd|" }),
                "a key after a pause shows at once");
        });
    }

    /// <summary>A line that comes above finds what was typed last, and so does Enter.</summary>
    [TestCase(true, new[] { "[INFO] one", "You: abc" }, TestName = "Paced: a line above")]
    [TestCase(false, new[] { "You: abc", "" }, TestName = "Paced: Enter")]
    public void WhateverComesNext_FindsTheWholeLine(bool isLogged, string[] shown)
    {
        using var opened = new LoggedScreen(isTypedOn: true);
        using var rows = new PacedRows(opened.Way, _clock);

        Show(rows, "a", "ab", "abc");
        if (isLogged) LoggedScreen.Log("[INFO] one");
        else opened.Way.Write("\n", ScreenColours.Plain);
        var atOnce = opened.Terminal.ReadRows();
        // The drawing that was still to come finds nothing left to do.
        _clock.Advance(PacedRows.Pace);

        Assert.Multiple(() =>
        {
            Assert.That(atOnce, Is.EqualTo(shown));
            Assert.That(opened.Terminal.ReadRows(), Is.EqualTo(shown));
        });
    }

    /// <summary>The next line shows at once, however soon it comes after the one before it.</summary>
    [Test]
    public void ANewLine_ShowsAtOnce()
    {
        using var opened = new LoggedScreen(isTypedOn: true);
        using var rows = new PacedRows(opened.Way, _clock);

        Show(rows, "a", "ab");
        opened.Way.Write("\n", ScreenColours.Plain);
        Show(rows, "");

        Assert.That(opened.Terminal.ReadRowsWithCursor(), Is.EqualTo(new[] { "You: ab", "You: |" }));
    }

    /// <summary>
    /// A paste of 5,000 letters that comes all at once writes the line only as it starts and as it ends, and all of it
    /// stands there.
    /// </summary>
    [Test]
    public void ALongPaste_IsNotDrawnForEachLetter()
    {
        using var opened = new LoggedScreen(isTypedOn: true);
        using var rows = new PacedRows(opened.Way, _clock);
        string text = string.Concat(Enumerable.Range(0, 5_000).Select(at => (char)('a' + at % 26)));
        int written = 0;
        opened.Terminal.Writing += () => written++;

        for (int length = 1; length <= text.Length; length++) Show(rows, text[..length]);
        opened.Way.Write("\n", ScreenColours.Plain);

        Assert.Multiple(() =>
        {
            Assert.That(written, Is.LessThan(2 * text.Length));
            Assert.That(string.Concat(opened.Terminal.ReadRows()), Is.EqualTo($"{You}{text}"));
        });
    }

    /// <summary>After the screen has closed nothing is drawn, by a key or by the timer.</summary>
    [Test]
    public void AScreenThatCloses_IsLeftAlone()
    {
        using var opened = new LoggedScreen(isTypedOn: true);
        using var rows = new PacedRows(opened.Way, _clock);
        Show(rows, "a", "ab");

        opened.Screen.Dispose();
        bool isWritten = false;
        opened.Terminal.Writing += () => isWritten = true;
        bool isShown = rows.TryShow(new TypedRows(You, ScreenColours.Accent, "abc", 3));
        _clock.Advance(PacedRows.Pace);

        Assert.Multiple(() =>
        {
            Assert.That(isShown, Is.False);
            Assert.That(isWritten, Is.False);
        });
    }

    /// <summary>
    /// A terminal that fails while the timer draws never brings the program down, and the next key is drawn.
    /// </summary>
    [Test]
    public void ATimerThatFails_IsNoEnd()
    {
        using var opened = new LoggedScreen(isTypedOn: true);
        using var rows = new PacedRows(opened.Way, _clock);
        Show(rows, "a", "ab");
        int left = 1;
        opened.Terminal.Writing += () =>
        {
            if (left-- == 1) throw new IOException("gone");
        };

        Assert.That(() => _clock.Advance(PacedRows.Pace), Throws.Nothing);
        _clock.Advance(PacedRows.Pace);
        Show(rows, "abc");

        Assert.That(opened.Terminal.ReadRowsWithCursor(), Is.EqualTo(new[] { "You: abc|" }));
    }

    /// <summary>Shows the line as it is after each of these keys, with the cursor at its end.</summary>
    private static void Show(PacedRows rows, params string[] texts)
    {
        foreach (string text in texts)
            Assert.That(rows.TryShow(new TypedRows(You, ScreenColours.Accent, text, text.Length)), Is.True);
    }
}
