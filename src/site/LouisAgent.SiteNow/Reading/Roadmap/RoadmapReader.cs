using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using LouisAgent.Web.Now;

namespace LouisAgent.SiteNow.Reading.Roadmap;

/// <summary>
/// Reads the roadmap's dates table into its milestones, in the table's order: each one's number, its name and when it
/// is expected, in the roadmap's own words. The roadmap's other tables are left alone.
/// </summary>
/// <remarks>
/// A pure function on the file's text, so it is tested on a copy of the real roadmap with no network. A row is read
/// with plain string methods: its first cell is "1. The engine and the API", a number and a name either side of the
/// first ". ", so splitting there says all a pattern would.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0057-regex-is-the-last-option.md">ADR 0057: a regular expression is the last option</seealso>
public static class RoadmapReader
{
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

    /// <summary>Reads every milestone of the dates table.</summary>
    public static IReadOnlyList<Milestone> Read(string roadmap) =>
    [
        .. DatesSection(roadmap)
            .Select(line => TryParse(line, out var milestone) ? milestone : null)
            .OfType<Milestone>()
    ];

    /// <summary>The lines between the dates table's heading and the next heading.</summary>
    private static IEnumerable<string> DatesSection(string roadmap) =>
        roadmap.Split('\n')
            .SkipWhile(line => !line.StartsWith(DatesHeading, StringComparison.Ordinal))
            .Skip(1)
            .TakeWhile(line => !line.StartsWith(HeadingStart, StringComparison.Ordinal));

    /// <summary>
    /// Reads one line of the dates table as a milestone. The header and the separator aren't milestones, since
    /// neither starts with a number.
    /// </summary>
    private static bool TryParse(string line, [NotNullWhen(true)] out Milestone? milestone)
    {
        milestone = null;
        if (!TableRow.TryParse(line, Cells, out var row)) return false;

        string named = row.Cells[MilestoneCell];
        int numberEnd = named.IndexOf(NumberEnd, StringComparison.Ordinal);
        if (numberEnd < 0) return false;
        if (!int.TryParse(named[..numberEnd], NumberStyles.None, CultureInfo.InvariantCulture, out int number))
            return false;

        milestone = new Milestone(number, named[(numberEnd + NumberEnd.Length)..], row.Cells[ExpectedCell]);
        return true;
    }
}
