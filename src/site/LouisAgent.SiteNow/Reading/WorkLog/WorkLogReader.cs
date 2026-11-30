using LouisAgent.Web.Now;

namespace LouisAgent.SiteNow.Reading.WorkLog;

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
    /// <summary>
    /// Reads the work log's dated rows from the last three weeks up to today, grouped by day. A closed parent's own
    /// row is left out when one of its children landed in the same weeks, since the children's rows already show
    /// that work.
    /// </summary>
    public static IReadOnlyList<ShippedDay> Read(string workLog, DateOnly today)
    {
        var recent = RecentDays.For(today);
        var rows = Rows(workLog).Where(row => recent.Holds(row.Day)).ToList();
        var shown = rows.Where(row => !rows.Any(other => row.Id.HasPart(other.Id)));

        return [.. shown.GroupBy(row => row.Day).OrderByDescending(day => day.Key).Select(Summarise)];
    }

    /// <summary>Every dated row of the work log, whatever its day.</summary>
    internal static IReadOnlyList<WorkLogRow> Rows(string workLog) =>
    [
        .. workLog.Split('\n')
            .Select(line => WorkLogRow.TryParse(line, out var row) ? row : null)
            .OfType<WorkLogRow>()
    ];

    /// <summary>One day's rows as the page shows them: its features and cleanups listed, its fixes counted.</summary>
    private static ShippedDay Summarise(IGrouping<DateOnly, WorkLogRow> rows) =>
        new(rows.Key, [.. rows.Where(row => !row.Id.IsFix).Select(row => row.Shipped)],
            rows.Count(row => row.Id.IsFix));
}
