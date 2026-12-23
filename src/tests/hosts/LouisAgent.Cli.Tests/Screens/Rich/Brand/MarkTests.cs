using LouisAgent.Cli.Screens.Rich;
using LouisAgent.Cli.Screens.Rich.Brand;
using LouisAgent.Cli.Tests.Terminal;

namespace LouisAgent.Cli.Tests.Screens.Rich.Brand;

/// <summary>louis-agent's mark is the one that was drawn for it, cell for cell, in colour and in one ink.</summary>
public class MarkTests
{
    /// <summary>
    /// The mark in colour, a cell between two spaces. V is the violet and W the white: <c>▄:V</c> is that character in
    /// violet, <c>[V]</c> a space on violet, <c>▄:W/V</c> the character in white on violet, and a dot an empty cell.
    /// </summary>
    private const string InColour = """
        ·    ▄:V  ▄:V  [V]  [V]  [V]    [V]  ▄:V  ▄:V  ·
        ▄:V  [V]  [V]  [V]  [W]  [V]    [V]  [V]  [V]  ▄:V
        [V]  [V]  [V]  [V]  [W]  [V]    [V]  [V]  [V]  [V]
        ▀:V  [V]  [V]  [V]  [W]  ▄:W/V  [V]  [V]  [V]  ▀:V
        ·    ▀:V  ▀:V  [V]  [V]  [V]    [V]  ▀:V  ▀:V  ·
        """;

    /// <summary>The mark in the terminal's own colour, the l an empty bar.</summary>
    private const string InOneInk = """
        · ▄ ▄ █ █ █ █ ▄ ▄ ·
        ▄ █ █ █ · █ █ █ █ ▄
        █ █ █ █ · █ █ █ █ █
        ▀ █ █ █ · █ █ █ █ ▀
        · ▀ ▀ █ █ █ █ ▀ ▀ ·
        """;

    /// <summary>Each cell has its character and its colours.</summary>
    [TestCase(true, InColour, TestName = "The mark: in violet and white")]
    [TestCase(false, InOneInk, TestName = "The mark: in one ink")]
    public void EveryCell_IsAsItWasDrawn(bool inTrueColour, string drawn)
    {
        var terminal = new FakeTerminal(80, inTrueColour);

        new RichConsole(terminal, 80, inTrueColour).DrawBrand(new Mark(inTrueColour));

        var expected = drawn.Split('\n')
            .Select(row => string.Join(' ', row.Split(' ', StringSplitOptions.RemoveEmptyEntries)));
        var shown = terminal.ReadLetters().Take(Mark.Rows)
            .Select(row => string.Join(' ', row.Select(cell => Describe(cell.Letter, cell.Colour))));
        Assert.That(shown, Is.EqualTo(expected));
    }

    /// <summary>A cell as the drawings above write it.</summary>
    private static string Describe(string letter, string colour) => (letter, colour) switch
    {
        (" ", "") => "·",
        (_, "") => letter,
        (_, "\u001B[38;2;107;77;255m") => $"{letter}:V",
        (" ", "\u001B[48;2;107;77;255m") => "[V]",
        (" ", "\u001B[48;2;255;255;255m") => "[W]",
        (_, "\u001B[38;2;255;255;255;48;2;107;77;255m") => $"{letter}:W/V",
        _ => $"{letter}?{colour[1..]}"
    };
}
