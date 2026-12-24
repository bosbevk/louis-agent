using LouisAgent.Cli.Screens.Rich.Boxes;
using Spectre.Console;

namespace LouisAgent.Cli.Screens.Rich.LastRow;

/// <summary>The row that turns while the person waits: one picture of it, and what they wait for.</summary>
/// <param name="picture">What turns, in the chat's colour.</param>
/// <param name="words">What the person waits for, with nothing in it hidden.</param>
internal sealed class TurningRow(string picture, string words) : ILastRow
{
    /// <summary>Nothing of it stays, since the wait is over when the chat goes on.</summary>
    public IReadOnlyList<(string Text, Style Style)> Stays => [];

    /// <summary>
    /// It keeps to one row whatever it says, and a window with no room for a word gets none of it.
    /// </summary>
    public DrawnRows? Draw(int width, int height)
    {
        // The row's last cell stays free, since a full row starts the next one.
        int room = width - 1 - CellRows.CountCells(picture);
        if (room < 1) return null;

        (string, Style)[] pieces =
        [
            (picture, ScreenColours.Accent), (CellRows.Cut($" {words}", room)[0], ScreenColours.Plain)
        ];
        return new DrawnRows(pieces);
    }
}
