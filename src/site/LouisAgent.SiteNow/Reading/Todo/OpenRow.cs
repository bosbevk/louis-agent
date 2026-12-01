using System.Diagnostics.CodeAnalysis;
using LouisAgent.Choices;
using LouisAgent.Web.Now.Phases;

namespace LouisAgent.SiteNow.Reading.Todo;

/// <summary>
/// One open row of the TODO: its id, the short headline a visitor reads, how many children its words say its work
/// has, which is what a tile's bar counts to, and its phase in the plan. F169's row says "seven children"; a row that
/// doesn't say how many has none, even when it names some, since its list may not be whole. A row whose phase isn't
/// one we know has none.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0040-records-for-values-classes-for-things.md">ADR 0040: records for values, classes for things</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0024-choices-are-enums.md">ADR 0024: choices are enums</seealso>
public sealed record OpenRow(ItemId Id, string Headline, int Children, WorkPhase? Phase)
{
    /// <summary>An open row has four cells: its id, its words, its phase and where its detail lives.</summary>
    private const int Cells = 4;

    /// <summary>Where the phase stands among the row's cells, after its id and its words.</summary>
    private const int PhaseCell = 2;

    /// <summary>What ends the phase's word in its cell, before the notes that may follow it.</summary>
    private static readonly char[] WordEnds = [' ', ','];

    /// <summary>
    /// Reads one line of the open table as a row. The header, the separator and a line outside the table aren't
    /// rows.
    /// </summary>
    internal static bool TryParse(string line, [NotNullWhen(true)] out OpenRow? row)
    {
        row = null;
        if (!TableRow.TryParse(line, Cells, out var table)) return false;
        if (!ItemId.TryParse(table.Cells[0], out var id)) return false;

        string what = table.Cells[1];
        int children = ChildCount.TryRead(what, out int stated) ? stated : 0;
        row = new OpenRow(id, HeadlineReader.Read(what), children, PhaseIn(table.Cells[PhaseCell]));
        return true;
    }

    /// <summary>
    /// The phase a Phase cell starts with, "Now" in "Now, after F41": its first word, read as the choice it names.
    /// A cell that is empty, or starts with a word that is no phase, gives none.
    /// </summary>
    private static WorkPhase? PhaseIn(string cell)
    {
        string first = cell.Split(WordEnds, 2, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "";
        return SettingChoice.TryParse<WorkPhase>(first, out var phase) ? phase : null;
    }
}
