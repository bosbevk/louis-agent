using Spectre.Console;
using Spectre.Console.Rendering;

namespace LouisAgent.Cli.Screens.Rich.Boxes;

/// <summary>
/// Texts under each other in a box with round corners, no wider than they need. A window too narrow for the box gets
/// the texts alone.
/// </summary>
/// <param name="texts">The texts, each starting a row of its own.</param>
internal sealed class RowsBox(params CellRows[] texts) : IRenderable
{
    /// <summary>The two edges, the space before the text and one letter of two cells.</summary>
    private const int NarrowestInside = 5;

    /// <summary>The texts as one drawing.</summary>
    private readonly Rows _rows = new(texts);

    /// <summary>The colour of the edges.</summary>
    public Style Edge { get; init; } = ScreenColours.Accent;

    /// <summary>The cells between the text and the right edge.</summary>
    public int SpaceAfter { get; init; } = 3;

    /// <inheritdoc/>
    public Measurement Measure(RenderOptions options, int maxWidth) => Fit(maxWidth).Measure(options, maxWidth);

    /// <inheritdoc/>
    public IEnumerable<Segment> Render(RenderOptions options, int maxWidth) => Fit(maxWidth).Render(options, maxWidth);

    /// <summary>What is drawn in this much space.</summary>
    private IRenderable Fit(int maxWidth)
    {
        // Spectre's box never ends drawing itself when there is no cell left inside its edges.
        if (maxWidth < NarrowestInside + SpaceAfter) return _rows;
        return new Panel(_rows)
        {
            Border = BoxBorder.Rounded,
            BorderStyle = Edge,
            Padding = new Padding(1, 0, SpaceAfter, 0)
        };
    }
}
