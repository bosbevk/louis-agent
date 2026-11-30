using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using LouisAgent.Web.Now;

namespace LouisAgent.SiteNow.Reading.WorkLog;

/// <summary>
/// One dated row of the work log's features, fixes or cleanups: its id, the day it landed and its words, and how the
/// page lists it.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0040-records-for-values-classes-for-things.md">ADR 0040: records for values, classes for things</seealso>
internal sealed record WorkLogRow(ItemId Id, DateOnly Day, string What)
{
    /// <summary>A dated row has three cells: its id, its day and its words.</summary>
    private const int Cells = 3;

    /// <summary>How the work log writes a day.</summary>
    private const string DayFormat = "yyyy-MM-dd";

    /// <summary>The row as the page lists it: its id and its headline.</summary>
    public ShippedItem Shipped => new(Id.Text, HeadlineReader.Read(What));

    /// <summary>
    /// Reads one line of the work log as a dated row. A header, a separator, an open row with no day, or a line
    /// outside a table isn't one.
    /// </summary>
    public static bool TryParse(string line, [NotNullWhen(true)] out WorkLogRow? row)
    {
        row = null;
        if (!TableRow.TryParse(line, Cells, out var table)) return false;
        if (!ItemId.TryParse(table.Cells[0], out var id)) return false;
        if (!DateOnly.TryParseExact(table.Cells[1], DayFormat, CultureInfo.InvariantCulture, DateTimeStyles.None,
                out var day)) return false;

        row = new WorkLogRow(id, day, table.Cells[2].Trim());
        return true;
    }
}
