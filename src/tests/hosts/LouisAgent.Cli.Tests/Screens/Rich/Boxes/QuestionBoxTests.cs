using LouisAgent.Cli.Messages.Holes;
using LouisAgent.Cli.Screens.Rich;
using LouisAgent.Cli.Screens.Rich.Typing;
using LouisAgent.Cli.Tests.Terminal;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Time.Testing;

namespace LouisAgent.Cli.Tests.Screens.Rich.Boxes;

/// <summary>
/// A yes counts only for what the person saw, so the question stands whole in its box, however long the call and
/// however narrow the window, and the line they answer on says again which tool it is about.
/// </summary>
public class QuestionBoxTests
{
    /// <summary>What says that nothing has run yet.</summary>
    private const string Waiting = "waiting for a yes";

    /// <summary>What the answer line ends with, after the tool's name.</summary>
    private const string Answers = "? [y] yes, [a] yes for this chat, [n] no: ";

    /// <summary>What it ends with where the call is asked about every time.</summary>
    private const string YesOrNo = "? [y] yes, [n] no: ";

    /// <summary>Values a box could lose a piece of, or be drawn crooked around.</summary>
    private static readonly Dictionary<string, string> Values = new()
    {
        ["300 spaces and a last word"] = $"once{new string(' ', 300)}TWICE",
        ["Japanese"] = "日本語のとても長いテキストは一文字で二つのセルを使うので、文字の数では切れない。",
        ["emoji"] = string.Concat(Enumerable.Repeat("👍ok🎉-", 20)),
        ["one long word"] = new string('x', 500),
        ["all of them"] = $"日本語👍{new string(' ', 300)}then🎉日本{new string('x', 90)} TWICE"
    };

    /// <summary>The names of the values, for a test each.</summary>
    private static IEnumerable<string> Names => Values.Keys;

    /// <summary>
    /// The whole call stands between straight edges, every space and the last word too, and reads back as it is.
    /// </summary>
    [Test]
    public void TheQuestion_StandsInItsBox_AndReadsBackWhole([ValueSource(nameof(Names))] string value,
        [Values(20, 40, 80)] int width)
    {
        string[] rows = Ask("Say", Values[value], width);

        int bottom = Array.FindIndex(rows, row => row.StartsWith('╰'));
        Assert.That(bottom, Is.GreaterThan(1), "it stands in a box");
        string[] inside = rows[1..bottom];
        Assert.Multiple(() =>
        {
            int[] widths = [.. rows[..(bottom + 1)].Select(FakeTerminal.CountCells).Distinct()];
            Assert.That(widths, Has.Length.EqualTo(1).And.All.AtMost(width), "straight, and inside the window");
            Assert.That(rows[0], Does.StartWith("╭─").And.EndWith("─╮"));
            Assert.That(inside, Is.All.StartsWith("│ ").And.All.EndsWith(" │"));
            Assert.That(ReadBack(inside), Is.EqualTo($"Run Say text=\"{Values[value]}\"?"));
            Assert.That(string.Concat(rows[(bottom + 1)..]), Is.EqualTo($"  Say{Answers}"));
        });
    }

    /// <summary>A call asked about every time stands in the same box, over a line that offers a yes or a no.</summary>
    [Test]
    public void ACallAskedEachTime_IsOfferedNoYesForTheChat([Values(20, 40, 80)] int width)
    {
        string[] rows = AskEachTime("Pay", width);

        int bottom = Array.FindIndex(rows, row => row.StartsWith('╰'));
        Assert.That(string.Concat(rows[(bottom + 1)..]), Is.EqualTo($"  Pay{YesOrNo}"));
    }

    /// <summary>Its shorter answer line leaves a long name more room, and still fits the window.</summary>
    [Test]
    public void ALongName_AskedEachTime_IsCutToFitItsShorterLine()
    {
        string[] rows = AskEachTime($"{new string('a', 100)}_end", 80);

        Assert.Multiple(() =>
        {
            Assert.That(rows[^1], Is.EqualTo($"  {new string('a', 55)}...{YesOrNo}"));
            Assert.That(FakeTerminal.CountCells(rows[^1]), Is.EqualTo(79));
        });
    }

    /// <summary>A short call has a box no wider than it needs.</summary>
    [Test]
    public void AShortCall_HasASmallBox() =>
        Assert.That(Ask("MoveHead", new Dictionary<string, object?> { ["pan"] = 20 }, 80), Is.EqualTo(new[]
        {
            "╭──────────────────────╮",
            "│ waiting for a yes    │",
            "│ Run MoveHead pan=20? │",
            "╰──────────────────────╯",
            $"  MoveHead{Answers}"
        }));

    /// <summary>
    /// The edge is yellow and the chat's own. Nothing inside it has a colour, and neither has the line the person
    /// answers on.
    /// </summary>
    [Test]
    public void OnlyTheEdge_HasAColour()
    {
        const string yellow = "\u001B[33m", normal = "\u001B[0m";
        var output = new StringWriter();
        var arguments = new Dictionary<string, object?> { ["amount"] = 5 };

        Ask("Pay", arguments, new RichConsole(output, 80));

        string edge = $"{yellow}│{normal}";
        string[] rows = output.ToString().ReplaceLineEndings("\n").Split('\n');
        Assert.Multiple(() =>
        {
            Assert.That(rows[1], Is.EqualTo($"{edge} {Waiting} {edge}"));
            Assert.That(rows[2], Is.EqualTo($"{edge} Run Pay amount=5? {edge}"));
            Assert.That(rows[^1], Is.EqualTo($"  Pay{Answers}"));
        });
    }

    /// <summary>
    /// A long name is cut on the answer line, so the answers fit beside it with room for the letter typed. The box
    /// above has it whole.
    /// </summary>
    [Test]
    public void ALongName_IsCutOnTheAnswerLineAlone()
    {
        string name = $"{new string('a', 100)}_end";

        string[] rows = Ask(name, "x", 80);

        Assert.Multiple(() =>
        {
            Assert.That(rows[^1], Is.EqualTo($"  {new string('a', 32)}...{Answers}"));
            Assert.That(FakeTerminal.CountCells(rows[^1]), Is.EqualTo(79));
            Assert.That(ReadBack(rows[1..^2]), Is.EqualTo($"Run {name} text=\"x\"?"));
        });
    }

    /// <summary>
    /// A server picks its tools' names, so one padded with spaces must not start a row of the answer line like a
    /// question of the chat's own.
    /// </summary>
    [Test]
    public void APaddedName_CantStartARow([Values(20, 40, 80)] int width)
    {
        List<string> pretending = [];
        for (int spaces = 0; spaces <= width; spaces++)
        {
            string[] rows = Ask($"Look{new string(' ', spaces)}Pay? [y] yes", "x", width);
            pretending.AddRange(rows.Where(row => row.TrimStart().StartsWith("Pay", StringComparison.Ordinal)));
        }

        Assert.That(pretending, Is.Empty);
    }

    /// <summary>However narrow the window, every letter of the call is there, and it ends.</summary>
    [Test]
    public void HoweverNarrowTheWindow_TheCallIsWhole([Range(1, 9)] int width)
    {
        string shown = string.Concat(Ask("Pay", "👍go", width)).Replace("│", "").Replace(" ", "");

        Assert.That(shown, Does.Contain("RunPaytext=\"👍go\"?"));
    }

    /// <summary>
    /// The text in the box after the words that open it: the rows put after each other, without what fills them up. A
    /// letter two cells wide that didn't fit leaves a space at the end of the row before it, which isn't the call's.
    /// </summary>
    private static string ReadBack(string[] inside)
    {
        string[] texts = [.. inside.Select(row => row[2..^2])];
        string title = "";
        int at = 0;
        while (title.Length < Waiting.Length) title += texts[at++].TrimEnd();
        Assert.That(title, Is.EqualTo(Waiting));

        for (int row = at; row < texts.Length - 1; row++)
            if (texts[row].EndsWith(' ') && FakeTerminal.CountCells(FirstLetter(texts[row + 1])) == 2)
                texts[row] = texts[row][..^1];
        return string.Concat(texts[at..]).TrimEnd();
    }

    /// <summary>A row's first letter, a picture as its pair.</summary>
    private static string FirstLetter(string row) => row.EnumerateRunes().First().ToString();

    /// <summary>The rows of a question about a call with this one text.</summary>
    private static string[] Ask(string tool, string text, int width) =>
        Ask(tool, new Dictionary<string, object?> { ["text"] = text }, width);

    /// <summary>The rows of a question about this call, in a window this wide.</summary>
    private static string[] Ask(string tool, Dictionary<string, object?> arguments, int width)
    {
        var terminal = new FakeTerminal(width);
        Ask(tool, arguments, new RichConsole(terminal, width));
        return [.. terminal.ReadRows()];
    }

    /// <summary>The rows of a question about a call asked about every time, in a window this wide.</summary>
    private static string[] AskEachTime(string tool, int width)
    {
        var terminal = new FakeTerminal(width);
        var asked = new AskToRunHoles(tool, "text=\"x\"");
        Open(new RichConsole(terminal, width)).ShowQuestion(asked, isAskedEachTime: true);
        return [.. terminal.ReadRows()];
    }

    /// <summary>A rich screen at which nothing was typed early.</summary>
    private static RichScreen Open(RichConsole console)
    {
        var noKeys = new EarlyKeys(() => false, () => { });
        return new RichScreen(console, new FakeTimeProvider(), terminal: null, noKeys);
    }

    /// <summary>Puts the call to a person, whose answer shows nowhere.</summary>
    private static void Ask(string tool, Dictionary<string, object?> arguments, RichConsole console)
    {
        var call = new FunctionCallContent("c1", tool, arguments);
        new ConsoleAsk(new StringReader("n\n"), Open(console)).Ask(new ToolApprovalRequestContent("r1", call));
    }
}
