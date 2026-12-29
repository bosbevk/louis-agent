using Spectre.Console;

namespace LouisAgent.Cli.Screens.Rich.LastRow;

/// <summary>What is written for a last row, piece by piece, and where that leaves the cursor.</summary>
/// <param name="Pieces">All of it, each piece in its style, with the line breaks between its rows.</param>
internal sealed record DrawnRows(IReadOnlyList<(string Text, Style Style)> Pieces)
{
    /// <summary>How many of its rows stand above the cursor's, so it can be taken away from its first row on.</summary>
    public int RowsAbove { get; init; }

    /// <summary>How many of its rows stand under the cursor's.</summary>
    public int RowsBelow { get; init; }

    /// <summary>
    /// The cursor's row as far as the cursor, written once more so the terminal itself puts the cursor there. None when
    /// the cursor belongs at the end, where it is already.
    /// </summary>
    public IReadOnlyList<(string Text, Style Style)>? BeforeCursor { get; init; }

    /// <summary>The same rows with one more under the last, and the cursor where it was.</summary>
    /// <param name="row">What stands on that row; it has to fit there.</param>
    public DrawnRows Under((string Text, Style Style) row) => this with
    {
        Pieces = Pieces.Append((Environment.NewLine, ScreenColours.Plain)).Append(row).ToArray(),
        RowsBelow = RowsBelow + 1,
        // A cursor at the end is no longer at the end of what is written, so its row is written once more as well.
        BeforeCursor = BeforeCursor ?? LastRow()
    };

    /// <summary>The pieces of the last row.</summary>
    private IReadOnlyList<(string Text, Style Style)> LastRow() =>
        Pieces.Reverse().TakeWhile(piece => piece.Text != Environment.NewLine).Reverse().ToArray();
}
