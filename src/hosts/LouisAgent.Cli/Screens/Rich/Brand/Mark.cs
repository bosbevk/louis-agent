using Spectre.Console.Rendering;

namespace LouisAgent.Cli.Screens.Rich.Brand;

/// <summary>
/// louis-agent's mark, a disc with an l in it, drawn from half and whole blocks that every terminal's font has.
/// </summary>
/// <param name="inTrueColour">Draw it in violet and white; else in the terminal's own colour, the l left empty.</param>
internal sealed class Mark(bool inTrueColour) : IRenderable
{
    /// <summary>How many cells wide it is.</summary>
    public const int Cells = 10;

    /// <summary>How many rows high it is.</summary>
    public const int Rows = 5;

    /// <summary>A cell of the l's stem in <see cref="Drawing"/>.</summary>
    private const char Stem = 'l';

    /// <summary>The cell of the l's foot, which in one ink is part of the disc.</summary>
    private const char Foot = 'f';

    /// <summary>A cell the disc fills.</summary>
    private const char Disc = '█';

    /// <summary>The disc in blocks, half ones at its edge, with a letter where the l is.</summary>
    private static readonly string[] Drawing =
    [
        " ▄▄████▄▄ ",
        "▄███l████▄",
        "████l█████",
        "▀███lf███▀",
        " ▀▀████▀▀ "
    ];

    /// <inheritdoc/>
    public Measurement Measure(RenderOptions options, int maxWidth) => new(Cells, Cells);

    /// <inheritdoc/>
    public IEnumerable<Segment> Render(RenderOptions options, int maxWidth)
    {
        foreach (string row in Drawing)
        {
            foreach (char cell in row) yield return inTrueColour ? DrawInColour(cell) : DrawInOneInk(cell);
            yield return Segment.LineBreak;
        }
    }

    /// <summary>
    /// One cell in violet and white. A cell that is all one colour is a space on it, since some fonts leave a line
    /// between two whole blocks.
    /// </summary>
    private static Segment DrawInColour(char cell) => cell switch
    {
        ' ' => new Segment(" "),
        Disc => new Segment(" ", BrandColours.Disc),
        Stem => new Segment(" ", BrandColours.Stem),
        Foot => new Segment("▄", BrandColours.Foot),
        _ => new Segment(cell.ToString(), BrandColours.DiscEdge)
    };

    /// <summary>One cell in the terminal's own colour.</summary>
    private static Segment DrawInOneInk(char cell) => new(cell switch
    {
        Stem => " ",
        Foot => Disc.ToString(),
        _ => cell.ToString()
    });
}
