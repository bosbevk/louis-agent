using System.Text;
using LouisAgent.Cli.Screens.Rich;
using LouisAgent.Cli.Screens.Rich.Boxes;
using LouisAgent.Cli.Tests.Terminal;

namespace LouisAgent.Cli.Tests.Screens.Rich.Boxes;

/// <summary>
/// Text cut into rows for a window loses nothing: put the rows after each other and it is all there, every space and
/// the last word too.
/// </summary>
public class CellRowsTests
{
    /// <summary>Every character there is, a picture as its pair.</summary>
    private static readonly string Every =
        string.Concat(Enumerable.Range(0, 0x110000).Where(Rune.IsValid).Select(char.ConvertFromUtf32));

    /// <summary>Texts that a cut by letters or by words would lose a piece of, or draw too wide.</summary>
    private static readonly Dictionary<string, string> Texts = new()
    {
        ["300 spaces and a last word"] = $"Run Pay{new string(' ', 300)}amount=5000",
        ["Japanese"] = "日本語のとても長いテキストは一文字で二つのセルを使うので、文字の数では切れない。",
        ["emoji"] = string.Concat(Enumerable.Repeat("👍ok 🎉", 20)),
        ["one long word"] = new string('x', 500)
    };

    /// <summary>The names of the texts, for a test each.</summary>
    private static IEnumerable<string> Names => Texts.Keys;

    /// <summary>The rows hold the whole text, and none is wider than the window.</summary>
    [Test]
    public void ALongText_ReadsBackWhole([ValueSource(nameof(Names))] string text, [Values(20, 40, 80)] int cells)
    {
        var rows = CellRows.Cut(Texts[text], cells);

        Assert.Multiple(() =>
        {
            Assert.That(string.Concat(rows), Is.EqualTo(Texts[text]));
            Assert.That(rows.Select(FakeTerminal.CountCells), Is.All.LessThanOrEqualTo(cells));
        });
    }

    /// <summary>In a box each row stands between two straight edges, and the text still reads back whole.</summary>
    [Test]
    public void InABox_TheEdgesStayStraight([ValueSource(nameof(Names))] string text, [Values(20, 40, 80)] int cells)
    {
        var terminal = new FakeTerminal(cells);
        var box = new RowsBox(new CellRows(Texts[text], ScreenColours.Plain));

        new RichConsole(terminal, cells).Draw(box);

        string[] drawn = [.. terminal.ReadRows().Where(row => row.Length > 0)];
        // An edge and a space stand before the text, and three spaces and an edge after it. A letter that didn't fit
        // leaves one more space.
        var inside = drawn[1..^1].Select(row => row[2..^4].TrimEnd());
        Assert.Multiple(() =>
        {
            Assert.That(drawn.Select(FakeTerminal.CountCells).Distinct().Count(), Is.EqualTo(1));
            Assert.That(inside, Is.EqualTo(CellRows.Cut(Texts[text], cells - 6).Select(row => row.TrimEnd())));
        });
    }

    /// <summary>
    /// A window with no room for a box shows the text without one, where Spectre would go on drawing for ever.
    /// </summary>
    [Test]
    public void HoweverNarrowTheWindow_TheTextIsWhole([Range(1, 9)] int cells)
    {
        var terminal = new FakeTerminal(cells);

        new RichConsole(terminal, cells).Draw(new RowsBox(new CellRows("👍go", ScreenColours.Plain)));

        string shown = string.Concat(terminal.ReadRows());
        Assert.Multiple(() =>
        {
            Assert.That(string.Concat("👍go".EnumerateRunes().Where(letter => shown.Contains(letter.ToString()))),
                Is.EqualTo("👍go"));
            Assert.That(shown.Contains('╭'), Is.EqualTo(cells >= 8));
        });
    }

    /// <summary>
    /// A row takes as much as fits. A letter two cells wide goes to the next row whole, and a mark stays with the
    /// letter it is on.
    /// </summary>
    [TestCase("abcdefgh", 3, "abc|def|gh", TestName = "Cut: every row full")]
    [TestCase("abc", 3, "abc", TestName = "Cut: it fits exactly")]
    [TestCase("日本語", 3, "日|本|語", TestName = "Cut: a wide letter that doesn't fit")]
    [TestCase("abe\u0301de\u0301", 3, "abe\u0301|de\u0301", TestName = "Cut: a mark on a letter")]
    [TestCase("  a  ", 2, "  |a | ", TestName = "Cut: spaces at the end")]
    [TestCase("", 3, "", TestName = "Cut: nothing is one empty row")]
    public void ARow_TakesWhatFits(string text, int cells, string rows) =>
        Assert.That(string.Join('|', CellRows.Cut(text, cells)), Is.EqualTo(rows));

    /// <summary>A window too narrow for even one letter still gets every letter, a row each, and it ends.</summary>
    [TestCase(1)]
    [TestCase(0)]
    [TestCase(-4)]
    public void AWindowTooNarrow_StillGetsEveryLetter(int cells) =>
        Assert.That(CellRows.Cut("日本", cells), Is.EqualTo(new[] { "日", "本" }));

    /// <summary>Not one character there is gets lost or changed, a million of them in one text.</summary>
    [Test]
    public void EveryCharacter_ReadsBack() =>
        Assert.That(string.Concat(CellRows.Cut(Every, 80)) == Every, Is.True);
}
