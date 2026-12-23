using Spectre.Console;

namespace LouisAgent.Cli.Screens.Rich.Brand;

/// <summary>
/// louis-agent's own violet and white, for its mark and for its row of the card. They are the only colours in the chat
/// the person's theme has no say in.
/// </summary>
internal static class BrandColours
{
    /// <summary>The violet of the mark's disc.</summary>
    private static readonly Color Violet = new(0x6B, 0x4D, 0xFF);

    /// <summary>The white of the l in it.</summary>
    private static readonly Color White = new(0xFF, 0xFF, 0xFF);

    /// <summary>The disc's edge, where a character fills half of its cell.</summary>
    public static Style DiscEdge { get; } = new(Violet);

    /// <summary>The disc itself.</summary>
    public static Style Disc { get; } = new(background: Violet);

    /// <summary>The l's stem.</summary>
    public static Style Stem { get; } = new(background: White);

    /// <summary>The l's foot, which fills half of its cell in the disc.</summary>
    public static Style Foot { get; } = new(White, Violet);

    /// <summary>
    /// The card's row that is louis-agent's own: violet on white, or the terminal's two colours turned round where it
    /// has no violet.
    /// </summary>
    public static Style OwnRow(bool inTrueColour) =>
        inTrueColour ? new Style(Violet, White) : new Style(decoration: Decoration.Invert);
}
