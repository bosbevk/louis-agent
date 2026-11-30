using LouisAgent.Web.Now;

namespace LouisAgent.SiteNow.Reading;

/// <summary>
/// Turns the work log into what landed lately, day by day: each day's features and cleanups by their headlines, and
/// its fixes counted, for the last three weeks, newest day first.
/// </summary>
/// <remarks>
/// A pure function on the file's text, and today is passed in rather than read from a clock, so it is tested on a
/// copy of the real work log with no network and no time that moves.
/// </remarks>
public static class WorkLogReader
{
    /// <summary>How many days back what landed is shown, today among them.</summary>
    private const int WindowDays = 21;

    /// <summary>Reads the work log's dated rows from the last three weeks up to today, grouped by day.</summary>
    public static IReadOnlyList<ShippedDay> Read(string workLog, DateOnly today)
    {
        // Today and the twenty days before it.
        var firstDay = today.AddDays(1 - WindowDays);

        var rows = workLog.Split('\n')
            .Select(line => WorkLogRow.TryParse(line, out var row) ? row : null)
            .OfType<WorkLogRow>()
            .Where(row => row.Day >= firstDay && row.Day <= today);

        return [.. rows.GroupBy(row => row.Day).OrderByDescending(day => day.Key).Select(Summarise)];
    }

    /// <summary>One day's rows as the page shows them: its features and cleanups listed, its fixes counted.</summary>
    private static ShippedDay Summarise(IGrouping<DateOnly, WorkLogRow> rows) =>
        new(rows.Key, [.. rows.Where(row => !row.IsFix).Select(row => row.Shipped)], rows.Count(row => row.IsFix));
}
