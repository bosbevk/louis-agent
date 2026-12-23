using Spectre.Console;
using Spectre.Console.Rendering;

namespace LouisAgent.Cli.Screens.Rich.Boxes;

/// <summary>
/// A text in a box with round corners, no wider than it needs. A window too narrow for the box gets the text alone.
/// </summary>
/// <param name="rows">The text.</param>
internal sealed class RowsBox(CellRows rows) : IRenderable
{
    /// <summary>The edges, the space inside them and one letter of two cells.</summary>
    private const int Narrowest = 8;

    /// <summary>The space between the text and the edges.</summary>
    private static readonly Padding Inside = new(1, 0, 3, 0);

    /// <inheritdoc/>
    public Measurement Measure(RenderOptions options, int maxWidth) => Fit(maxWidth).Measure(options, maxWidth);

    /// <inheritdoc/>
    public IEnumerable<Segment> Render(RenderOptions options, int maxWidth) => Fit(maxWidth).Render(options, maxWidth);

    /// <summary>What is drawn in this much space.</summary>
    private IRenderable Fit(int maxWidth)
    {
        // Spectre's box never ends drawing itself when there is no cell left inside its edges.
        if (maxWidth < Narrowest) return rows;
        return new Panel(rows)
        {
            Border = BoxBorder.Rounded,
            BorderStyle = ScreenColours.Accent,
            Padding = Inside
        };
    }
}
