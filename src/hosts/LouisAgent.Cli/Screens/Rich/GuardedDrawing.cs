using LouisAgent.Cli.Text;
using Spectre.Console.Rendering;

namespace LouisAgent.Cli.Screens.Rich;

/// <summary>
/// A drawing whose text can't drive the terminal: a character that would is written as its code, and only a colour
/// comes through beside the text.
/// </summary>
/// <remarks>
/// Decorator over any drawing. Spectre keeps a drawing's text and its colours apart until it writes them, and this
/// stands at that last moment, so whoever makes a drawing can't forget to guard what a model or a tool put in it.
/// </remarks>
/// <param name="drawing">What is drawn.</param>
internal sealed class GuardedDrawing(IRenderable drawing) : IRenderable
{
    /// <inheritdoc/>
    public Measurement Measure(RenderOptions options, int maxWidth) => drawing.Measure(options, maxWidth);

    /// <inheritdoc/>
    public IEnumerable<Segment> Render(RenderOptions options, int maxWidth) =>
        drawing.Render(options, maxWidth).Select(Guard);

    /// <summary>
    /// The same piece as text and a colour alone. A link leaves its address behind, and a piece that was meant for the
    /// terminal itself shows as text.
    /// </summary>
    private static Segment Guard(Segment piece)
    {
        // A line break inside a drawing is its own, so each line is guarded apart.
        var lines = piece.Text.Split('\n').Select(PlainTextWriter.EscapeToOneLine);
        return new Segment(string.Join('\n', lines), piece.Style);
    }
}
