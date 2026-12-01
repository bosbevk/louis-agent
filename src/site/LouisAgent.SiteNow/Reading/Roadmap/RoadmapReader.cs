using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using LouisAgent.Web.Now;

namespace LouisAgent.SiteNow.Reading.Roadmap;

/// <summary>
/// Reads the roadmap's dates table into its milestones, in the table's order: each one's number, its name and when it
/// is expected, in the roadmap's own words. The first row is the current milestone and the rest are ahead of it, and
/// it reads the current milestone's work too, the items the first row's work left names. The roadmap's other tables
/// are left alone.
/// </summary>
/// <remarks>
/// A pure function on the file's text, so it is tested on a copy of the real roadmap with no network. A row is read
/// with plain string methods: its first cell is "1. The engine and the API", a number and a name either side of the
/// first ". ", so splitting there says all a pattern would.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0057-regex-is-the-last-option.md">ADR 0057: a regular expression is the last option</seealso>
public static class RoadmapReader
{
    /// <summary>Where the work a milestone still has left stands in a row, after the milestone.</summary>
    private const int WorkLeftCell = 1;

    /// <summary>The heading the dates table stands under.</summary>
    private const string DatesHeading = "### When, at the pace so far";

    /// <summary>How the next heading starts, where the dates table's section has ended.</summary>
    private const string HeadingStart = "#";

    /// <summary>
    /// A row of the dates table has four cells: the milestone, the work left, the days of work and when.
    /// </summary>
    private const int Cells = 4;

    /// <summary>Where the milestone stands in a row, and where when it is expected does.</summary>
    private const int MilestoneCell = 0;

    private const int ExpectedCell = 3;

    /// <summary>What stands between a milestone's number and its name, "1. The engine and the API".</summary>
    private const string NumberEnd = ". ";

    /// <summary>
    /// One row of the dates table: its milestone, and the work it still has left, in the roadmap's words.
    /// </summary>
    private sealed record DatesRow(Milestone Milestone, string WorkLeft);

    /// <summary>Reads every milestone of the dates table.</summary>
    public static IReadOnlyList<Milestone> Read(string roadmap) => [.. Rows(roadmap).Select(row => row.Milestone)];

    /// <summary>The current milestone, the dates table's first, or none when the roadmap has no dates table.</summary>
    public static Milestone? Current(string roadmap) => Rows(roadmap).FirstOrDefault()?.Milestone;

    /// <summary>The milestones after the current one, in the table's order.</summary>
    public static IReadOnlyList<Milestone> Ahead(string roadmap) =>
        [.. Rows(roadmap).Skip(1).Select(row => row.Milestone)];

    /// <summary>
    /// The current milestone's work: every item the first row's work left names, in the order it names them, a
    /// child's id as it is written there. None when the roadmap has no dates table.
    /// </summary>
    public static IReadOnlyList<ItemId> CurrentWork(string roadmap) =>
        Rows(roadmap).FirstOrDefault() is { } current ? ItemId.AllIn(current.WorkLeft) : [];

    /// <summary>The dates table's rows, in the table's order.</summary>
    private static IEnumerable<DatesRow> Rows(string roadmap) =>
        DatesSection(roadmap).Select(line => TryParse(line, out var row) ? row : null).OfType<DatesRow>();

    /// <summary>The lines between the dates table's heading and the next heading.</summary>
    private static IEnumerable<string> DatesSection(string roadmap) =>
        roadmap.Split('\n')
            .SkipWhile(line => !line.StartsWith(DatesHeading, StringComparison.Ordinal))
            .Skip(1)
            .TakeWhile(line => !line.StartsWith(HeadingStart, StringComparison.Ordinal));

    /// <summary>
    /// Reads one line of the dates table as a milestone and its work left. The header and the separator aren't
    /// milestones, since neither starts with a number.
    /// </summary>
    private static bool TryParse(string line, [NotNullWhen(true)] out DatesRow? row)
    {
        row = null;
        if (!TableRow.TryParse(line, Cells, out var table)) return false;

        string named = table.Cells[MilestoneCell];
        int numberEnd = named.IndexOf(NumberEnd, StringComparison.Ordinal);
        if (numberEnd < 0) return false;
        if (!int.TryParse(named[..numberEnd], NumberStyles.None, CultureInfo.InvariantCulture, out int number))
            return false;

        var milestone = new Milestone(number, named[(numberEnd + NumberEnd.Length)..], table.Cells[ExpectedCell]);
        row = new DatesRow(milestone, table.Cells[WorkLeftCell]);
        return true;
    }
}
