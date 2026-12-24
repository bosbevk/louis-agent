using LouisAgent.Cli.Lines;
using LouisAgent.Cli.Looks;
using LouisAgent.Cli.Screens.Plain;
using LouisAgent.Cli.Tests.Terminal;

namespace LouisAgent.Cli.Tests.Lines;

/// <summary>
/// A program's line starts with a mark the chat puts there, on either screen, so one that copies a row of the chat's
/// never looks like it.
/// </summary>
[NonParallelizable]
public class LineMarkTests
{
    /// <summary>The code of the chat's own colour.</summary>
    private const string Accent = "\u001B[36m";

    /// <summary>Rows a person knows as the chat's own, or as the mark itself, and a line with nothing in it.</summary>
    private static readonly string[] Texts =
    [
        "    done: siren off", "[stopped]", "  > Pay amount=5", "You: yes",
        "  Pay? [y] yes, [a] yes for this chat, [n] no: ", "* The gate is open", ""
    ];

    /// <summary>In the chat in colour the row is the mark and then the text, shown at once or put in later.</summary>
    [Test]
    public void InColour_ALineStartsWithTheMark([ValueSource(nameof(Texts))] string text, [Values] bool isReplaced)
    {
        using var opened = new LoggedScreen();
        opened.OpenChat();
        opened.Way.HoldLog();

        Show(opened.OwnLines, text, isReplaced);
        opened.Way.LetLogGo();

        Assert.That(opened.Terminal.ReadRows(), Is.EqualTo(new[] { $"* {text}", "" }));
    }

    /// <summary>In the plain chat it is the same row.</summary>
    [Test]
    public void InThePlainChat_ALineStartsWithTheMark([ValueSource(nameof(Texts))] string text,
        [Values] bool isReplaced)
    {
        using var written = new StringWriter();
        var lines = new ChatLines();
        using var screen = new PlainScreen(written, lines: lines);
        screen.ShowWelcome(new CliLook(), opening: null);
        int opening = written.ToString().Length;

        Show(lines, text, isReplaced);
        screen.AskForMessage();

        Assert.That(written.ToString()[opening..].ReplaceLineEndings("\n"), Is.EqualTo($"* {text}\nYou: "));
    }

    /// <summary>
    /// Only the mark has the chat's colour. One that the text brings has none, so the two can be told apart.
    /// </summary>
    [Test]
    public void OnlyTheMark_IsColoured()
    {
        using var opened = new LoggedScreen(12);
        opened.OpenChat();

        opened.OwnLines.TryShow("* The gate is open\n* and more");

        var letters = opened.Terminal.ReadLetters();
        Assert.Multiple(() =>
        {
            Assert.That(letters[0].Take(2), Is.EqualTo(new[] { ("*", Accent), (" ", Accent) }));
            Assert.That(letters.SelectMany(row => row).Skip(2).Select(letter => letter.Colour), Is.All.Empty);
        });
    }

    /// <summary>A log message has no mark, and neither has the chat's own word about lines it left out.</summary>
    [Test]
    public void WhatIsNoLineOfTheProgram_HasNoMark()
    {
        using var opened = new LoggedScreen();
        opened.OpenChat();
        opened.Way.HoldLog();

        LoggedScreen.Log("[INFO] one");
        opened.OwnLines.TryShow("never shown");
        opened.OwnLines.TryShow(new string('a', HeldMessages.MostLineCharacters));
        opened.Way.LetLogGo();

        Assert.That(opened.Terminal.ReadRows().Take(2),
            Is.EqualTo(new[] { "[INFO] one", "Older lines from this program left out: 1." }));
    }

    /// <summary>A text as long as there is room for stays whole: the mark comes on top of it and takes none.</summary>
    [Test]
    public void TheMark_TakesNoRoomOfTheText()
    {
        using var opened = new LoggedScreen(HeldMessages.MostLineCharacters + 10);
        opened.OpenChat();
        string text = new('a', HeldMessages.MostLineCharacters);

        opened.OwnLines.TryShow(text);

        Assert.That(opened.Terminal.ReadRows(), Is.EqualTo(new[] { $"* {text}", "" }));
    }

    /// <summary>
    /// The mark counts in the width of its row, so no row is wider than the window, and no letter of the text is lost
    /// in any of them.
    /// </summary>
    [Test]
    public void InANarrowWindow_NoRowIsTooWide()
    {
        const string text = "日本語 gate";
        List<string> wrong = [];
        for (int width = 8; width <= 14; width++)
        {
            using var opened = new LoggedScreen(width);
            opened.OpenChat();

            opened.OwnLines.TryShow(text);

            string[] rows = [.. opened.Terminal.ReadRows()];
            bool isFurtherIn = rows[1..^1].All(row => row.StartsWith("      ", StringComparison.Ordinal));
            string whole = string.Concat(rows[1..^1].Select(row => row.Replace("      ", "")).Prepend(rows[0]));
            if (!isFurtherIn || whole != $"* {text}") wrong.Add($"{width}: {string.Join('/', rows)}");
        }

        Assert.That(wrong, Is.Empty);
    }

    /// <summary>A window with room for the mark alone, or not even for that, shows the text all the same.</summary>
    [Test]
    public void InAWindowOfAFewCells_NothingFails([Range(1, 7)] int width)
    {
        using var opened = new LoggedScreen(width);
        opened.OpenChat();

        Assert.That(opened.OwnLines.TryShow("gate"), Is.True);

        string shown = string.Concat(opened.Terminal.ReadRows()).Replace(" ", "");
        Assert.That(shown, Is.EqualTo("*gate"));
    }

    /// <summary>Shows the text, at once or in the place of another that waits.</summary>
    private static void Show(ChatLines lines, string text, bool isReplaced)
    {
        lines.TryShow(isReplaced ? "before" : text, out var line);
        if (isReplaced) Assert.That(line!.TryReplace(text), Is.True);
    }
}
