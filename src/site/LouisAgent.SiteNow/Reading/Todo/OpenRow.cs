using System.Diagnostics.CodeAnalysis;

namespace LouisAgent.SiteNow.Reading.Todo;

/// <summary>
/// One open row of the TODO: its id, the short headline a visitor reads, and the parts its words name, which are
/// what a tile's bar counts. F169's row names F169.1 to F169.7; a row that names no child has no parts.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0040-records-for-values-classes-for-things.md">ADR 0040: records for values, classes for things</seealso>
public sealed record OpenRow(ItemId Id, string Headline, IReadOnlyList<ItemId> Parts)
{
    /// <summary>An open row has four cells: its id, its words, its phase and where its detail lives.</summary>
    private const int Cells = 4;

    /// <summary>
    /// Reads one line of the open table as a row. The header, the separator and a line outside the table aren't
    /// rows. Its parts are the ids its words name that are its own children, so a mention of another item's child
    /// isn't counted.
    /// </summary>
    internal static bool TryParse(string line, [NotNullWhen(true)] out OpenRow? row)
    {
        row = null;
        if (!TableRow.TryParse(line, Cells, out var table)) return false;
        if (!ItemId.TryParse(table.Cells[0], out var id)) return false;

        string what = table.Cells[1];
        row = new OpenRow(id, HeadlineReader.Read(what), [.. ItemId.AllIn(what).Where(id.HasPart)]);
        return true;
    }
}
