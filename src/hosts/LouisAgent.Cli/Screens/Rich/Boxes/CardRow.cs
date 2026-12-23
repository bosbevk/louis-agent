using Spectre.Console;
using Spectre.Console.Rendering;

namespace LouisAgent.Cli.Screens.Rich.Boxes;

/// <summary>
/// One row of the card: a text, and an address at its other end. It is as wide as it is told, so its colour goes from
/// edge to edge, and only the address is left out when both don't fit.
/// </summary>
/// <param name="Text">The text, with nothing in it hidden. One too long goes on in rows of its own.</param>
/// <param name="Style">What the row is written in.</param>
internal sealed record CardRow(string Text, Style Style)
{
    /// <summary>The space on each side of the row, inside the edges.</summary>
    private const string Side = " ";

    /// <summary>The cells a text keeps after it when it has a row to itself.</summary>
    private const int SpaceAfter = 2;

    /// <summary>The cells between a text and an address at the least.</summary>
    private const int Between = 3;

    /// <summary>The web address, with nothing in it hidden; none when there is none to show.</summary>
    public string? Address { get; init; }

    /// <summary>What the address is written in.</summary>
    public Style AddressStyle { get; init; } = Style;

    /// <summary>How many cells wide the row is when nothing of it is left out or cut.</summary>
    public int Cells => (2 * Side.Length) + CellRows.CountCells(Text) + (Address is null
        ? SpaceAfter
        : Between + CellRows.CountCells(Address));

    /// <summary>The row in this many cells, with as many more under it as the text needs.</summary>
    public IEnumerable<Segment> Draw(int cells)
    {
        int room = cells - (2 * Side.Length);
        int between = Address is null ? 0 : room - CellRows.CountCells(Text) - CellRows.CountCells(Address);
        if (between >= Between) return DrawBoth(Address!, between);

        return CellRows.Cut(Text, room).SelectMany(row => DrawAlone(row, room));
    }

    /// <summary>The text at one end and the address at the other.</summary>
    private IEnumerable<Segment> DrawBoth(string address, int between)
    {
        yield return new Segment($"{Side}{Text}{new string(' ', between)}", Style);
        yield return new Segment(address, AddressStyle);
        yield return new Segment(Side, Style);
        yield return Segment.LineBreak;
    }

    /// <summary>A piece of the text on a row to itself.</summary>
    private IEnumerable<Segment> DrawAlone(string piece, int room)
    {
        string after = new(' ', Math.Max(room - CellRows.CountCells(piece), 0));
        yield return new Segment($"{Side}{piece}{after}{Side}", Style);
        yield return Segment.LineBreak;
    }
}
