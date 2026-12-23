using LouisAgent.Abstractions.Messages;
using LouisAgent.Choices;
using LouisAgent.Cli.Looks;
using LouisAgent.Cli.Messages;
using LouisAgent.Cli.Screens;
using LouisAgent.Cli.Screens.Plain;
using LouisAgent.Cli.Screens.Rich;
using LouisAgent.Cli.Tests.Hosting;
using LouisAgent.Cli.Tests.Terminal;

namespace LouisAgent.Cli.Tests.Screens.Rich;

/// <summary>
/// A chat opens with the program's name and its table of what is working. In colour the name stands in a box; in plain
/// text the same words stand without one, and a program that gives no look has the screen it always had.
/// </summary>
[NonParallelizable]
public class WelcomeTests
{
    /// <summary>What the program says before the first question.</summary>
    private const string Opening = "Pretend on this Eye: camera.";

    /// <summary>A program's name and three rows, one with nothing more to say.</summary>
    private static readonly CliLook Look = new()
    {
        Name = "Nagwag",
        Status =
        [
            new CliStatus("Camera", "ok", CliStatusLevel.Good) { Note = "real" },
            new CliStatus("Gate motor", "slow", CliStatusLevel.Warning) { Note = "check the rail" },
            new CliStatus("Horn", "off", CliStatusLevel.Bad)
        ]
    };

    /// <summary>How to use the chat, the two lines under its name.</summary>
    private static readonly string[] Help =
    [
        MessageText.Format(CliUserText.BannerHelp), MessageText.Format(CliUserText.BannerCommands).TrimEnd('\n')
    ];

    /// <summary>The table's rows, its columns three spaces apart.</summary>
    private static readonly string[] Table =
    [
        "  Camera       ok     real", "  Gate motor   slow   check the rail", "  Horn         off"
    ];

    /// <summary>The name in a box, how to use the chat, the table, and what the program says.</summary>
    [Test]
    public void InColour_TheNameStandsInABox_AndTheTableUnderTheHelp() =>
        Assert.That(ShowRich(Look, Opening), Is.EqualTo(new[]
        {
            "╭──────────╮",
            "│ Nagwag   │",
            "╰──────────╯",
            Help[0], Help[1],
            Table[0], Table[1], Table[2],
            "",
            Opening,
            "",
            ""
        }));

    /// <summary>The plain screen says the same words, and draws nothing.</summary>
    [Test]
    public void InPlainText_TheSameWordsStandWithoutABox() =>
        Assert.That(ShowPlain(Look, Opening), Is.EqualTo(new[]
        {
            "=== Nagwag ===",
            Help[0], Help[1],
            Table[0], Table[1], Table[2],
            "",
            Opening,
            "",
            ""
        }));

    /// <summary>A program that gives no name gets the chat's own, and one that gives no rows gets no table.</summary>
    [TestCase(null)]
    [TestCase("")]
    [TestCase("  \n")]
    public void WithNoNameAndNoRows_TheChatOpensUnderItsOwnName(string? name)
    {
        var look = new CliLook { Name = name };

        Assert.Multiple(() =>
        {
            Assert.That(ShowRich(look), Is.EqualTo(new[]
            {
                "╭───────────────────╮", "│ Louis Agent CLI   │", "╰───────────────────╯", Help[0], Help[1], "", ""
            }));
            Assert.That(ShowPlain(look), Is.EqualTo(new[] { "=== Louis Agent CLI ===", Help[0], Help[1], "", "" }));
        });
    }

    /// <summary>
    /// What a program hands over is text and nothing else, so what Spectre would read as a colour shows as it was
    /// typed, a bracket that never closes too.
    /// </summary>
    [TestCase("[red]x[/]")]
    [TestCase("[oops")]
    public void MarkupInAnyText_ShowsAsTyped(string text)
    {
        var look = new CliLook
        {
            Name = text,
            Status = [new CliStatus(text, text, CliStatusLevel.Good) { Note = text }]
        };
        string row = $"  {text}   {text}   {text}";

        Assert.Multiple(() =>
        {
            string[] rich = ShowRich(look, text), plain = ShowPlain(look, text);
            Assert.That(rich[1], Is.EqualTo($"│ {text}   │"));
            Assert.That(plain[0], Is.EqualTo($"=== {text} ==="));
            Assert.That(rich[5..8], Is.EqualTo(new[] { row, "", text }));
            Assert.That(plain[3..6], Is.EqualTo(new[] { row, "", text }));
        });
    }

    /// <summary>
    /// A character that doesn't show is its code in every text of the look, on both screens, so a value the program
    /// read from elsewhere can't clear the screen or start a row of its own.
    /// </summary>
    [Test]
    public void AHiddenCharacterInAnyText_IsItsCode()
    {
        const string text = "a\u001B[2J\nb\t\u202Ec", shown = @"a\u001B[2J\nb\t\u202Ec";
        var look = new CliLook
        {
            Name = text,
            Status = [new CliStatus(text, text) { Note = text }]
        };

        Assert.Multiple(() =>
        {
            string[] rich = ShowRich(look), plain = ShowPlain(look);
            Assert.That(rich[1], Is.EqualTo($"│ {shown}   │"));
            Assert.That(plain[0], Is.EqualTo($"=== {shown} ==="));
            Assert.That(rich[5], Is.EqualTo($"  {shown}   {shown}   {shown}"));
            Assert.That(plain[3], Is.EqualTo(rich[5]));
        });
    }

    /// <summary>
    /// A name too long for the window goes on inside its box, whose edges stay straight beside letters two cells wide.
    /// </summary>
    [TestCase("The gate, the garage and everything else that moves", TestName = "In 20 cells: a very long name")]
    [TestCase("日本語のとても長い名前のプログラム", TestName = "In 20 cells: a Japanese name")]
    [TestCase("👍👍👍👍👍👍👍👍👍👍 ok", TestName = "In 20 cells: a name of emoji")]
    public void ALongName_GoesOnInsideItsBox(string name)
    {
        string[] box = [.. ShowRich(new CliLook { Name = name }, width: 20).TakeWhile(row => !row.StartsWith("Type"))];

        Assert.Multiple(() =>
        {
            Assert.That(box, Has.Length.GreaterThan(3));
            Assert.That(box.Select(FakeTerminal.CountCells), Is.All.EqualTo(20).Or.All.EqualTo(19));
            Assert.That(string.Concat(box[1..^1].Select(row => row[2..^4])).TrimEnd(), Is.EqualTo(name));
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
        var look = new CliLook { Status = [new CliStatus(name, word, CliStatusLevel.Good) { Note = note }] };

        string shown = string.Concat(ShowRich(look, width: width));

        var lost = $"{name}{word}{note}".EnumerateRunes().Where(letter => !shown.Contains(letter.ToString()));
        Assert.That(lost, Is.Empty);
    }

    /// <summary>However narrow the window, the chat opens.</summary>
    [Test]
    public void HoweverNarrowTheWindow_TheChatOpens([Range(1, 20)] int width) =>
        Assert.That(string.Concat(ShowRich(Look, Opening, width)), Does.Contain('N').And.Contain('w'));

    /// <summary>The level colours the word alone, which is there to read without it.</summary>
    [TestCase(CliStatusLevel.Neutral, "ok")]
    [TestCase(CliStatusLevel.Good, "\u001B[32mok\u001B[0m")]
    [TestCase(CliStatusLevel.Warning, "\u001B[33mok\u001B[0m")]
    [TestCase(CliStatusLevel.Bad, "\u001B[31mok\u001B[0m")]
    public void ALevel_ColoursItsWordAlone(CliStatusLevel level, string word)
    {
        var output = new StringWriter();
        var look = new CliLook { Status = [new CliStatus("Camera", "ok", level) { Note = "real" }] };

        new RichScreen(new RichConsole(output, 200)).ShowWelcome(look, opening: null);

        Assert.That(output.ToString(), Does.Contain($"  Camera   {word}   real"));
    }

    /// <summary>The look a program gives is what its chat opens with, on whichever screen its terminal gets.</summary>
    [TestCase(true, "│ Nagwag   │", TestName = "A program's look: in colour")]
    [TestCase(false, "=== Nagwag ===", TestName = "A program's look: in plain text")]
    public async Task AProgramsLook_OpensItsChat(bool isRich, string name)
    {
        var program = new TerminalProgram("exit");
        var facts = Terminals.Rich with { ShowsColour = isRich };

        await program.RunAsync(host =>
            CliHost.RunCliAsync(host, [], [TestToolset.Web.Wire()], Opening, Look, facts));

        string shown = program.Output.Replace("\u001B[36m", "").Replace("\u001B[0m", "");
        Assert.That(shown, Does.Contain(name).And.Contain("  Camera ").And.Contain(Opening));
    }

    /// <summary>A script reads a single question's reply, so neither the name nor the table is shown.</summary>
    [Test]
    public async Task ASinglePrompt_ShowsNoneOfTheLook()
    {
        var program = new TerminalProgram();

        await program.RunAsync(host => host.RunCliAsync(["hello"], [TestToolset.Web.Wire()], Opening, Look));

        Assert.Multiple(() =>
        {
            Assert.That(program.Output.Trim(), Is.EqualTo(TerminalProgram.Answer));
            Assert.That(program.Errors, Does.Contain(Opening).And.Not.Contain("Nagwag").And.Not.Contain("Camera"));
        });
    }

    /// <summary>What the rich screen opens with in a window this wide, the spaces at a row's end aside.</summary>
    private static string[] ShowRich(CliLook look, string? opening = null, int width = 200)
    {
        var terminal = new FakeTerminal(width);
        new RichScreen(new RichConsole(terminal, width)).ShowWelcome(look, opening);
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
