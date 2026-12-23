using LouisAgent.Abstractions.Messages;
using LouisAgent.Choices;
using LouisAgent.Cli.Looks;
using LouisAgent.Cli.Messages;
using LouisAgent.Cli.Screens;
using LouisAgent.Cli.Screens.Plain;
using LouisAgent.Cli.Screens.Rich;
using LouisAgent.Cli.Tests.Hosting;
using LouisAgent.Cli.Tests.Terminal;
using Microsoft.Extensions.Time.Testing;

namespace LouisAgent.Cli.Tests.Screens.Rich;

/// <summary>
/// A chat opens with who it is, how to use it and the program's table of what is working. In colour the first stands in
/// a card beside louis-agent's mark; in plain text the same words stand under each other.
/// </summary>
[NonParallelizable]
public class WelcomeTests
{
    /// <summary>What the program says before the first question.</summary>
    private const string Opening = "Made up on this computer: the numbers.";

    /// <summary>How to use the chat, the one line above the table.</summary>
    private const string Help = "Type 'exit' to quit; Ctrl+C stops a reply; /help lists the commands";

    /// <summary>The row that is the framework's own, with the version the chat runs on.</summary>
    private static readonly string RunsOn = $"Runs on louis-agent {FrameworkVersion.Read()}";

    /// <summary>All a program can give, with three rows, one with nothing more to say.</summary>
    private static readonly CliLook Look = new()
    {
        Name = "Sums",
        Version = "1.0.0",
        Purpose = "Works out your sums.",
        Address = "sums.example",
        Status =
        [
            new CliStatus("Calculator", "ok")
            {
                Level = CliStatusLevel.Good,
                Note = "for your sums"
            },
            new CliStatus("Printer", "slow")
            {
                Level = CliStatusLevel.Warning,
                Note = "check the paper"
            },
            new CliStatus("Scanner", "off") { Level = CliStatusLevel.Bad }
        ]
    };

    /// <summary>The table's rows, its columns three spaces apart.</summary>
    private static readonly string[] Table =
    [
        "  Calculator   ok     for your sums", "  Printer      slow   check the paper", "  Scanner      off"
    ];

    /// <summary>The card, one line on how to use the chat, the table, and what the program says.</summary>
    [Test]
    public void InColour_TheHelpAndTheTableStandUnderTheCard()
    {
        string[] shown = ShowRich(Look, Opening);

        Assert.Multiple(() =>
        {
            Assert.That(shown[3], Does.StartWith("▄███ ████▄     │ Sums 1.0.0 "));
            Assert.That(shown[3], Does.EndWith(" sums.example │"));
            Assert.That(shown[4], Does.Contain("│ Works out your sums. "));
            Assert.That(shown[5], Does.Contain($"│ {RunsOn} ").And.EndsWith(" framework.louis-agent.dev │"));
            Assert.That(shown[7..], Is.EqualTo(new[]
            {
                "", "", Help, Table[0], Table[1], Table[2], "", Opening, "", ""
            }));
        });
    }

    /// <summary>The plain screen says the same words one under another, and draws nothing.</summary>
    [Test]
    public void InPlainText_TheSameWordsStandUnderEachOther() =>
        Assert.That(ShowPlain(Look, Opening), Is.EqualTo(new[]
        {
            "=== Sums 1.0.0 ===",
            "sums.example",
            "Works out your sums.",
            RunsOn,
            "framework.louis-agent.dev",
            Help,
            Table[0], Table[1], Table[2],
            "",
            Opening,
            "",
            ""
        }));

    /// <summary>In plain text too, what a program leaves out has no row.</summary>
    [Test]
    public void InPlainText_ANameAlone_StandsWithWhatItRunsOn()
    {
        var look = new CliLook { Name = "Sums" };

        Assert.That(ShowPlain(look), Is.EqualTo(new[]
        {
            "=== Sums ===", RunsOn, "framework.louis-agent.dev", Help, "", ""
        }));
    }

    /// <summary>A program that gives no name gets louis-agent's, and one that gives no rows gets no table.</summary>
    [TestCase(null)]
    [TestCase("")]
    [TestCase("  \n")]
    public void WithNoNameAndNoRows_TheChatOpensAsLouisAgent(string? name)
    {
        var look = new CliLook { Name = name };

        Assert.Multiple(() =>
        {
            string[] rich = ShowRich(look);
            Assert.That(rich[4], Is.EqualTo("████ █████     │ louis-agent   │"));
            Assert.That(string.Concat(rich), Does.Not.Contain("Runs on"));
            Assert.That(rich[7..], Is.EqualTo(new[] { "", "", Help, "", "" }));
            Assert.That(ShowPlain(look), Is.EqualTo(new[] { "=== louis-agent ===", Help, "", "" }));
        });
    }

    /// <summary>
    /// What a program hands over is text and nothing else, so what Spectre would read as a colour shows as it was
    /// typed, a bracket that never closes too.
    /// </summary>
    [TestCase("[red]x[/]")]
    [TestCase("[oops")]
    public void MarkupInAnyText_ShowsAsTyped(string text) => ShowsInEveryPlace(text, text);

    /// <summary>
    /// A character that doesn't show is its code in every text of the look, on both screens, so a value the program
    /// read from elsewhere can't clear the screen or start a row of its own.
    /// </summary>
    [Test]
    public void AHiddenCharacterInAnyText_IsItsCode() =>
        ShowsInEveryPlace("a\u001B[2J\nb\t\u202Ec", @"a\u001B[2J\nb\t\u202Ec");

    /// <summary>
    /// A name too long for the window goes on inside its box, whose edges stay straight beside letters two cells wide.
    /// </summary>
    [TestCase("The gate, the garage and everything else that moves", TestName = "In 20 cells: a very long name")]
    [TestCase("日本語のとても長い名前のプログラム", TestName = "In 20 cells: a Japanese name")]
    [TestCase("👍👍👍👍👍👍👍👍👍👍 ok", TestName = "In 20 cells: a name of emoji")]
    public void ALongName_GoesOnInsideItsBox(string name)
    {
        var look = new CliLook { Name = name };

        string[] box = [.. ShowRich(look, width: 20).TakeWhile(row => !row.StartsWith("Type"))];

        // The name goes on up to the empty row where the purpose would be.
        var named = box.Skip(1).TakeWhile(row => row.Trim('│', ' ').Length > 0).ToArray();
        Assert.Multiple(() =>
        {
            Assert.That(named, Has.Length.GreaterThan(1));
            Assert.That(box.Select(FakeTerminal.CountCells), Is.All.EqualTo(20));
            // A letter two cells wide that didn't fit leaves one more space, and no name here has two in a row.
            Assert.That(string.Concat(named.Select(row => row[2..^2])).Replace("  ", " ").TrimEnd(), Is.EqualTo(name));
        });
    }

    /// <summary>
    /// In a narrow window each text of the table goes on in its own column, and no letter of it is lost. Under 14 cells
    /// a column has no room for a letter two cells wide.
    /// </summary>
    [Test]
    public void InANarrowWindow_TheTableKeepsEveryLetter([Range(14, 20)] int width)
    {
        // None of these letters is one of the help's, so each that shows is the table's.
        const string name = "カメラ前", word = "ßæøðþĸ", note = "👍本物です";
        var part = new CliStatus(name, word)
        {
            Level = CliStatusLevel.Good,
            Note = note
        };
        var look = new CliLook { Status = [part] };

        string shown = string.Concat(ShowRich(look, width: width));

        var lost = $"{name}{word}{note}".EnumerateRunes().Where(letter => !shown.Contains(letter.ToString()));
        Assert.That(lost, Is.Empty);
    }

    /// <summary>However narrow the window, the chat opens.</summary>
    [Test]
    public void HoweverNarrowTheWindow_TheChatOpens([Range(1, 20)] int width) =>
        Assert.That(string.Concat(ShowRich(Look, Opening, width)), Does.Contain('S').And.Contain('W'));

    /// <summary>The level colours the word alone, which is there to read without it.</summary>
    [TestCase(CliStatusLevel.Neutral, "ok")]
    [TestCase(CliStatusLevel.Good, "\u001B[32mok\u001B[0m")]
    [TestCase(CliStatusLevel.Warning, "\u001B[33mok\u001B[0m")]
    [TestCase(CliStatusLevel.Bad, "\u001B[31mok\u001B[0m")]
    public void ALevel_ColoursItsWordAlone(CliStatusLevel level, string word)
    {
        var output = new StringWriter();
        var part = new CliStatus("Camera", "ok")
        {
            Level = level,
            Note = "real"
        };
        var look = new CliLook { Status = [part] };

        new RichScreen(new RichConsole(output, 200), new FakeTimeProvider()).ShowWelcome(look, opening: null);

        Assert.That(output.ToString(), Does.Contain($"  Camera   {word}   real"));
    }

    /// <summary>
    /// The look a program gives is what its chat opens with, on whichever screen its terminal gets, and the mark is in
    /// violet only where the terminal shows it.
    /// </summary>
    [TestCase(true, true, "│ Sums 1.0.0 ", TestName = "A program's look: in 24-bit colour")]
    [TestCase(true, false, "│ Sums 1.0.0 ", TestName = "A program's look: in sixteen colours")]
    [TestCase(false, false, "=== Sums 1.0.0 ===", TestName = "A program's look: in plain text")]
    public async Task AProgramsLook_OpensItsChat(bool isRich, bool inTrueColour, string name)
    {
        var program = new TerminalProgram("exit");
        var facts = Terminals.Rich with
        {
            ShowsColour = isRich,
            ShowsTrueColour = inTrueColour
        };

        await program.RunAsync(host =>
            CliHost.RunCliAsync(host, [], [TestToolset.Web.Wire()], Opening, Look, facts));

        string shown = program.Output;
        foreach (string code in new[] { "\u001B[38;5;6m", "\u001B[36m", "\u001B[0m" }) shown = shown.Replace(code, "");
        Assert.Multiple(() =>
        {
            Assert.That(shown, Does.Contain(name).And.Contain("  Calculator ").And.Contain(Opening));
            Assert.That(shown.Contains("\u001B[48;2;107;77;255m"), Is.EqualTo(inTrueColour));
        });
    }

    /// <summary>A script reads a single question's reply, so nothing of the look is shown.</summary>
    [Test]
    public async Task ASinglePrompt_ShowsNoneOfTheLook()
    {
        var program = new TerminalProgram();

        await program.RunAsync(host => host.RunCliAsync(["hello"], [TestToolset.Web.Wire()], Opening, Look));

        Assert.Multiple(() =>
        {
            Assert.That(program.Output.Trim(), Is.EqualTo(TerminalProgram.Answer));
            Assert.That(program.Errors, Does.Contain(Opening).And.Not.Contain("Sums").And.Not.Contain("Calculator"));
        });
    }

    /// <summary>
    /// Checks that a text given in every place of the look is there in each, on both screens, written as this.
    /// </summary>
    private static void ShowsInEveryPlace(string text, string shown)
    {
        var part = new CliStatus(text, text)
        {
            Level = CliStatusLevel.Good,
            Note = text
        };
        var look = new CliLook
        {
            Name = text,
            Version = text,
            Purpose = text,
            Address = text,
            Status = [part]
        };
        string row = $"  {shown}   {shown}   {shown}";

        Assert.Multiple(() =>
        {
            string[] rich = ShowRich(look), plain = ShowPlain(look);
            Assert.That(rich[3], Does.Contain($"│ {shown} {shown} ").And.EndsWith($" {shown} │"));
            Assert.That(rich[4], Does.Contain($"│ {shown} ").And.EndsWith("  │"));
            Assert.That(rich[10], Is.EqualTo(row));
            Assert.That(plain[..3], Is.EqualTo(new[] { $"=== {shown} {shown} ===", shown, shown }));
            Assert.That(plain[6], Is.EqualTo(row));
        });
    }

    /// <summary>What the rich screen opens with in a window this wide, the spaces at a row's end aside.</summary>
    private static string[] ShowRich(CliLook look, string? opening = null, int width = 200)
    {
        var terminal = new FakeTerminal(width);
        new RichScreen(new RichConsole(terminal, width), new FakeTimeProvider()).ShowWelcome(look, opening);
        return [.. terminal.ReadRows().Select(row => row.TrimEnd())];
    }

    /// <summary>What the plain screen opens with, the spaces at a row's end aside.</summary>
    private static string[] ShowPlain(CliLook look, string? opening = null)
    {
        var output = new StringWriter();
        IChatScreen screen = new PlainScreen(output);
        screen.ShowWelcome(look, opening);
        return [.. output.ToString().ReplaceLineEndings("\n").Split('\n').Select(row => row.TrimEnd())];
    }
}
