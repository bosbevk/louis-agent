using LouisAgent.Cli.Looks;
using LouisAgent.Cli.Screens.Rich.Brand;
using Spectre.Console;
using Spectre.Console.Rendering;

namespace LouisAgent.Cli.Screens.Rich.Boxes;

/// <summary>
/// The card a chat opens with: whose chat it is, what for, and what it runs on, with louis-agent's mark beside it. In a
/// narrower window the mark goes first and then an address, and no other word is ever left out.
/// </summary>
internal sealed class WelcomeCard : IRenderable
{
    /// <summary>The two edges, the space beside each, and one letter of two cells.</summary>
    private const int Narrowest = 6;

    /// <summary>The cells between the mark and the card.</summary>
    private const int Between = 5;

    /// <summary>The card's edges, one on each side and one above and below.</summary>
    private const int Edges = 2;

    /// <summary>The blank rows above the mark, and those below it.</summary>
    private const int BlankRows = 2;

    /// <summary>The card's rows, top to bottom.</summary>
    private readonly IReadOnlyList<CardRow> _rows;

    /// <summary>What stands beside the card.</summary>
    private readonly Mark _mark;

    /// <summary>The card for these words.</summary>
    /// <param name="words">What it says.</param>
    /// <param name="inTrueColour">The terminal shows louis-agent's violet; else the mark is in one ink.</param>
    public WelcomeCard(WelcomeWords words, bool inTrueColour)
    {
        _mark = new Mark(inTrueColour);

        var title = new CardRow(words.Title, ScreenColours.Plain)
        {
            Address = words.Address,
            AddressStyle = ScreenColours.Accent
        };
        List<CardRow> rows = [title];
        // Above louis-agent's own row there is always one for what the program is for, so that row is always the third.
        if (words.Purpose is not null || words.RunsOn is not null)
            rows.Add(new CardRow(words.Purpose ?? "", ScreenColours.Plain));
        if (words.RunsOn is { } runsOn)
        {
            var own = new CardRow(runsOn, BrandColours.OwnRow(inTrueColour)) { Address = words.FrameworkAddress };
            rows.Add(own);
        }

        _rows = rows;
    }

    /// <summary>How many cells wide the card is with everything in it.</summary>
    private int Cells => _rows.Max(row => row.Cells) + Edges;

    /// <inheritdoc/>
    public Measurement Measure(RenderOptions options, int maxWidth) => Fit(maxWidth).Measure(options, maxWidth);

    /// <inheritdoc/>
    public IEnumerable<Segment> Render(RenderOptions options, int maxWidth) => Fit(maxWidth).Render(options, maxWidth);

    /// <summary>What is drawn in this much space.</summary>
    private IRenderable Fit(int maxWidth)
    {
        if (maxWidth >= Mark.Cells + Between + Cells) return DrawBesideMark();
        return maxWidth >= Narrowest
            ? DrawCard()
            : new Rows([.. _rows.Select(row => new CellRows(row.Text, row.Style))]);
    }

    /// <summary>The card in the middle of the mark's height, with blank rows above and below the two.</summary>
    private Rows DrawBesideMark()
    {
        var forMark = new GridColumn { Padding = new Padding(0, 0, Between, 0) };
        var forCard = new GridColumn { Padding = new Padding(0, 0, 0, 0) };
        var beside = new Grid().AddColumn(forMark).AddColumn(forCard);
        int above = (Mark.Rows - _rows.Count - Edges) / 2;
        beside.AddRow(_mark, new Rows([.. DrawBlank(above), DrawCard()]));

        return new Rows([.. DrawBlank(BlankRows), beside, .. DrawBlank(BlankRows)]);
    }

    /// <summary>The rows in a box with round corners, which each of them fills from edge to edge.</summary>
    private Panel DrawCard() => new(new Inside(_rows))
    {
        Border = BoxBorder.Rounded,
        BorderStyle = ScreenColours.Accent,
        Padding = new Padding(0, 0, 0, 0)
    };

    /// <summary>Rows with nothing on them.</summary>
    private static IEnumerable<IRenderable> DrawBlank(int rows) =>
        Enumerable.Repeat(new CellRows("", ScreenColours.Plain), rows);

    /// <summary>What stands inside the card's edges.</summary>
    private sealed class Inside(IReadOnlyList<CardRow> rows) : IRenderable
    {
        /// <inheritdoc/>
        public Measurement Measure(RenderOptions options, int maxWidth) =>
            new(0, Math.Min(rows.Max(row => row.Cells), maxWidth));

        /// <inheritdoc/>
        public IEnumerable<Segment> Render(RenderOptions options, int maxWidth) =>
            rows.SelectMany(row => row.Draw(maxWidth));
    }
}
