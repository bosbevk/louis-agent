using LouisAgent.Cli.Looks;
using LouisAgent.Cli.Screens.Rich;
using LouisAgent.Cli.Screens.Rich.Boxes;
using LouisAgent.Cli.Tests.Terminal;

namespace LouisAgent.Cli.Tests.Screens.Rich.Boxes;

/// <summary>
/// The card says whose chat it is, what for and what it runs on, beside louis-agent's mark. In a narrower window the
/// mark goes first, then an address, and never another word.
/// </summary>
public class WelcomeCardTests
{
    /// <summary>The version of louis-agent these cards name.</summary>
    private const string Framework = "0.3.2";

    /// <summary>The colour of the card's edges and of the program's address, by its number in 24 bits.</summary>
    private const string Accent = "\u001B[38;5;6m";

    /// <summary>louis-agent's own row where the terminal shows its violet.</summary>
    private const string VioletOnWhite = "\u001B[38;2;107;77;255;48;2;255;255;255m";

    /// <summary>What stands around the card's text and is no word of it.</summary>
    private static readonly char[] Frame = [' ', '╭', '╮', '╰', '╯', '─', '│'];

    /// <summary>A program that gives all there is to give.</summary>
    private static readonly CliLook Sums = new()
    {
        Name = "Sums",
        Version = "1.0.0",
        Purpose = "Works out your sums, and shows you every step on the way.",
        Address = "sums.example"
    };

    /// <summary>The whole opening, with two blank rows above the mark and two below it.</summary>
    [Test]
    public void TheCard_StandsBesideTheMark_AsHighAsItIs() =>
        Assert.That(string.Join('\n', Show(Sums, 80)), Is.EqualTo("""


             ▄▄████▄▄      ╭─────────────────────────────────────────────────────────────╮
            ▄███ ████▄     │ Sums 1.0.0                                     sums.example │
            ████ █████     │ Works out your sums, and shows you every step on the way.   │
            ▀███ ████▀     │ Runs on louis-agent 0.3.2         framework.louis-agent.dev │
             ▀▀████▀▀      ╰─────────────────────────────────────────────────────────────╯



            """));

    /// <summary>
    /// Whatever a program leaves out, or gives as nothing but spaces, leaves its place empty and the rest where it was.
    /// </summary>
    [TestCaseSource(nameof(LessThanAll))]
    public void WhatAProgramLeavesOut_IsNotThere(CliLook look, string[] inside) =>
        Assert.That(ReadCard(Show(look, 200)), Is.EqualTo(inside));

    /// <summary>
    /// With no name the chat is louis-agent's own: the box has its name alone, in the middle of the mark, and a version
    /// that belongs to nothing isn't shown.
    /// </summary>
    [TestCase(null, null)]
    [TestCase("", "")]
    [TestCase("  \n", "0.1.0")]
    public void WithNoName_TheCardIsLouisAgentsOwn(string? name, string? version)
    {
        var look = new CliLook
        {
            Name = name,
            Version = version
        };

        Assert.That(string.Join('\n', Show(look, 80)), Is.EqualTo("""


             ▄▄████▄▄
            ▄███ ████▄     ╭───────────────╮
            ████ █████     │ louis-agent   │
            ▀███ ████▀     ╰───────────────╯
             ▀▀████▀▀



            """));
    }

    /// <summary>
    /// The edges and the program's address are in the chat's colour, the program's words in the terminal's own, and
    /// louis-agent's row is violet on white from edge to edge.
    /// </summary>
    [Test]
    public void InTrueColour_OnlyLouisAgentsRowIsViolet()
    {
        var card = ReadColours(Sums, 80, inTrueColour: true);

        Assert.Multiple(() =>
        {
            Assert.That(card[0], Is.EqualTo(new[] { ($"╭{new string('─', 61)}╮", Accent) }));
            Assert.That(card[1], Is.EqualTo(new[]
            {
                ("│", Accent), ($" Sums 1.0.0{new string(' ', 37)}", ""), ("sums.example", Accent),
                (" ", ""), ("│", Accent)
            }));
            Assert.That(card[2], Is.EqualTo(new[]
            {
                ("│", Accent), (" Works out your sums, and shows you every step on the way.   ", ""), ("│", Accent)
            }));
            Assert.That(card[3], Is.EqualTo(new[]
            {
                ("│", Accent),
                ($" Runs on louis-agent 0.3.2{new string(' ', 9)}framework.louis-agent.dev ", VioletOnWhite),
                ("│", Accent)
            }));
        });
    }

    /// <summary>Without 24-bit colour louis-agent's row is the terminal's own two colours, turned round.</summary>
    [Test]
    public void InSixteenColours_LouisAgentsRowIsReversed()
    {
        const string cyan = "\u001B[36m", reversed = "\u001B[7m";

        var card = ReadColours(Sums, 80, inTrueColour: false);

        Assert.Multiple(() =>
        {
            Assert.That(card[1][2], Is.EqualTo(("sums.example", cyan)));
            Assert.That(card[3], Is.EqualTo(new[]
            {
                ("│", cyan),
                ($" Runs on louis-agent 0.3.2{new string(' ', 9)}framework.louis-agent.dev ", reversed),
                ("│", cyan)
            }));
        });
    }

    /// <summary>
    /// The mark stands where the whole card fits beside it. One cell less and the card is alone, as wide as before.
    /// </summary>
    [Test]
    public void InANarrowerWindow_TheMarkGoesFirst()
    {
        string[] beside = [.. Show(Sums, 78).Skip(2).Take(5).Select(row => row[15..])];

        string[] alone = Show(Sums, 77);

        Assert.That(alone, Is.EqualTo(beside.Append("")));
    }

    /// <summary>
    /// Then an address goes, each once there are no three cells left between it and its text. It is there whole or not
    /// at all.
    /// </summary>
    [TestCase(57, true, true)]
    [TestCase(56, true, false)]
    [TestCase(29, true, false)]
    [TestCase(28, false, false)]
    public void ThenAnAddressGoes_ThatNoLongerFitsBesideItsText(int width, bool programs, bool frameworks)
    {
        string shown = string.Concat(Show(Sums, width));

        Assert.Multiple(() =>
        {
            Assert.That(shown.Contains("sums.example"), Is.EqualTo(programs));
            Assert.That(shown.Contains(".example"), Is.EqualTo(programs));
            Assert.That(shown.Contains("framework.louis-agent.dev"), Is.EqualTo(frameworks));
            Assert.That(shown.Contains(".dev"), Is.EqualTo(frameworks));
        });
    }

    /// <summary>However narrow the window, no other word is lost, and the card fits with its edges straight.</summary>
    [Test]
    public void NoOtherWord_IsEverLost([Range(1, 80)] int width)
    {
        string[] rows = Show(Sums, width);

        string shown = string.Concat(string.Concat(rows).Where(letter => !Frame.Contains(letter)));
        // From six cells on there is a box.
        string[] card = [.. rows.Where(row => row.Contains('│')).Select(row => row[row.IndexOf('│')..])];
        Assert.Multiple(() =>
        {
            foreach (string text in new[] { "Sums 1.0.0", Sums.Purpose!, "Runs on louis-agent 0.3.2" })
                Assert.That(shown, Does.Contain(text.Replace(" ", "")));
            Assert.That(card.Length > 0, Is.EqualTo(width >= 6));
            Assert.That(card.Select(FakeTerminal.CountCells).Distinct().Count(), Is.LessThanOrEqualTo(1));
            Assert.That(rows.Select(FakeTerminal.CountCells), Is.All.LessThanOrEqualTo(width));
        });
    }

    /// <summary>A text that goes on in the next row is still on white from edge to edge there.</summary>
    [Test]
    public void LouisAgentsRow_IsWhiteWhereItGoesOn()
    {
        var card = ReadColours(Sums, 20, inTrueColour: true);

        // Sixteen cells for the text and one on each side of it.
        Assert.That(card[^3..^1], Is.EqualTo(new[]
        {
            new[] { ("│", Accent), (" Runs on louis-ag ", VioletOnWhite), ("│", Accent) },
            new[] { ("│", Accent), (" ent 0.3.2        ", VioletOnWhite), ("│", Accent) }
        }));
    }

    /// <summary>Letters two cells wide, in a name, a purpose or an address, leave the edges straight.</summary>
    [Test]
    public void LettersTwoCellsWide_LeaveTheEdgesStraight([Values(20, 40, 80, 120)] int width)
    {
        var look = new CliLook
        {
            Name = "日本語のとても長い名前",
            Purpose = "夜の見張り 👍",
            Address = "日本語.example"
        };

        var edges = Show(look, width).Where(row => row.EndsWith('│')).Select(FakeTerminal.CountCells);

        Assert.That(edges.Distinct().Count(), Is.EqualTo(1));
    }

    /// <summary>What a program can leave out, and what the three rows of its card then say.</summary>
    private static IEnumerable<TestCaseData> LessThanAll()
    {
        const string runsOn = "Runs on louis-agent 0.3.2", address = "framework.louis-agent.dev";
        const string purpose = "Works out your sums, and shows you every step on the way.  ";
        // With a purpose the card is as wide as that makes it, and without one as wide as louis-agent's row.
        string wide = $"{runsOn}         {address}", narrow = $"{runsOn}   {address}";

        yield return Case(Sums with { Version = null }, "no version",
            $"Sums{new string(' ', 43)}sums.example", purpose, wide);
        yield return Case(Sums with { Purpose = null }, "no purpose",
            $"Sums 1.0.0{new string(' ', 31)}sums.example", new string(' ', 53), narrow);
        yield return Case(Sums with { Address = null }, "no address",
            $"Sums 1.0.0{new string(' ', 49)}", purpose, wide);
        yield return Case(Sums with { Version = null, Address = null }, "the name alone on its row",
            $"Sums{new string(' ', 55)}", purpose, wide);

        var nameAlone = new CliLook { Name = "Sums" };
        yield return Case(nameAlone, "the name alone",
            $"Sums{new string(' ', 49)}", new string(' ', 53), narrow);

        var onlySpaces = new CliLook
        {
            Name = "Sums",
            Version = " ",
            Purpose = "\n",
            Address = ""
        };
        yield return Case(onlySpaces, "only spaces",
            $"Sums{new string(' ', 49)}", new string(' ', 53), narrow);
    }

    /// <summary>A look, what its card says inside its edges, and what it is called in the test's name.</summary>
    private static TestCaseData Case(CliLook look, string name, params string[] inside) =>
        new TestCaseData(look, inside).SetArgDisplayNames(name);

    /// <summary>What a card's rows say, without the edges and the one space beside each.</summary>
    private static string[] ReadCard(string[] rows) =>
        [.. rows.Where(row => row.EndsWith('│')).Select(row => row[(row.IndexOf('│') + 2)..^2])];

    /// <summary>What a window this wide shows of the opening, in one ink, the spaces at a row's end aside.</summary>
    private static string[] Show(CliLook look, int width) =>
        [.. Draw(look, width, inTrueColour: false).ReadRows().Select(row => row.TrimEnd())];

    /// <summary>The card's rows in pieces of one colour, from its top edge to its bottom one.</summary>
    private static (string Text, string Colour)[][] ReadColours(CliLook look, int width, bool inTrueColour) =>
    [
        .. Draw(look, width, inTrueColour).ReadLetters()
            .Select(row => row.SkipWhile(cell => !"╭│╰".Contains(cell.Letter)).ToArray())
            .Where(row => row.Length > 0)
            .Select(Join)
    ];

    /// <summary>The letters beside each other in one colour as one piece.</summary>
    private static (string Text, string Colour)[] Join((string Letter, string Colour)[] row)
    {
        List<(string Text, string Colour)> pieces = [];
        foreach (var (letter, colour) in row)
        {
            if (pieces.Count > 0 && pieces[^1].Colour == colour) pieces[^1] = ($"{pieces[^1].Text}{letter}", colour);
            else pieces.Add((letter, colour));
        }

        return [.. pieces];
    }

    /// <summary>A terminal this wide with the opening drawn on it.</summary>
    private static FakeTerminal Draw(CliLook look, int width, bool inTrueColour)
    {
        var terminal = new FakeTerminal(width, inTrueColour);
        var words = WelcomeWords.Of(look, Framework);
        new RichConsole(terminal, width, inTrueColour).DrawBrand(new WelcomeCard(words, inTrueColour));
        return terminal;
    }
}
