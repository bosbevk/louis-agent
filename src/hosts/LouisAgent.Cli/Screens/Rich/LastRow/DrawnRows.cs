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
}
