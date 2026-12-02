using System.Text.RegularExpressions;

namespace LouisAgent.Core.Tests.Docs;

/// <summary>
/// The work log (<c>src/docs/work-log.md</c>) is the one record of what is open and what was finished: every fix in
/// the fixes table has a row, the open table counts its rows, every done row is dated, and the counts at the top are
/// the rows below, so the table read for "when and what" can't fall behind.
/// </summary>
public partial class WorkLogTests
{
    private static readonly string Root = TestPaths.RepoRoot;

    /// <summary>
    /// The work log's text with LF line endings, whatever the checkout wrote, since the checks below look for
    /// <c>\n</c>.
    /// </summary>
    private static string WorkLog => File.ReadAllText(Path.Combine(Root, "src/docs/work-log.md"))
        .ReplaceLineEndings("\n");

    /// <summary>A fixes-table row's id: matches <c>| FX46 | A photo …</c>.</summary>
    [GeneratedRegex(@"^\| (FX\d+) \|", RegexOptions.Multiline)]
    private static partial Regex FixesIds();

    /// <summary>
    /// A done row: matches <c>| F61.5 | 2026-11-07 | Passkeys |</c> and gives the id; a child of a child
    /// (<c>F106.3.1</c>) counts too.
    /// </summary>
    [GeneratedRegex(@"^\| ((?:FX|F|CL)\d+(?:\.\d+)*) \| \d{4}-\d{2}-\d{2} \|", RegexOptions.Multiline)]
    private static partial Regex DoneRows();

    /// <summary>
    /// An open row, under the Open heading: matches <c>| F61 | Accounts, tenants … | Next |</c> (no date) and gives
    /// the id.
    /// </summary>
    [GeneratedRegex(@"^\| ((?:FX|F|CL)\d+(?:\.\d+)*) \| [^|\d][^|]* \| [^|]+ \|\r?$", RegexOptions.Multiline)]
    private static partial Regex OpenRows();

    /// <summary>A counts row: matches <c>| Fixes (`FX`) | 55 | 0 |</c> and gives the kind, done and open.</summary>
    [GeneratedRegex(@"^\| \w+ \(`(F|FX|CL)`\) \| (\d+) \| (\d+) \|", RegexOptions.Multiline)]
    private static partial Regex Counts();

    /// <summary>Everything the work log says is finished, by id; the write-ups' test reads it too.</summary>
    internal static HashSet<string> Done() => [.. DoneRows().Matches(WorkLog).Select(m => m.Groups[1].Value)];

    /// <summary>Everything the work log still lists as open, by id.</summary>
    private static HashSet<string> Open() => [.. OpenRows().Matches(WorkLog).Select(m => m.Groups[1].Value)];

    /// <summary>Which of the three counts an id belongs to: a feature, a fix or a cleanup.</summary>
    private static string Kind(string id) => id.StartsWith("FX") ? "FX" : id.StartsWith("CL") ? "CL" : "F";

    /// <summary>A fix can't be in the fixes table without its dated row here.</summary>
    [Test]
    public void EveryFixInTheTable_HasARow()
    {
        var named = FixesIds().Matches(File.ReadAllText(Path.Combine(Root, "src/docs/fixes/README.md")))
            .Select(m => m.Groups[1].Value).Distinct();

        Assert.That(named.Except(Done()), Is.Empty, "add the row to src/docs/work-log.md");
    }

    /// <summary>
    /// The open table says how many items it holds, as the /now page and a reader count on, and names each once. A
    /// done feature may still be open for its leftovers, so open and done can share an id.
    /// </summary>
    [Test]
    public void TheOpenTable_SaysHowManyItHolds_AndNamesEachOnce()
    {
        var open = OpenRows().Matches(WorkLog).Select(m => m.Groups[1].Value).ToList();

        Assert.Multiple(() =>
        {
            Assert.That(open, Is.Unique);
            Assert.That(WorkLog, Does.Contain($"\n## Open ({open.Count})\n"),
                "the open table's heading counts its rows");
        });
    }

    /// <summary>
    /// Every row has a real date, no id is listed twice, and the counts at the top are the rows below.
    /// </summary>
    [Test]
    public void TheCounts_AreTheRows()
    {
        var done = DoneRows().Matches(WorkLog).Select(m => m.Groups[1].Value).ToList();
        var counts = Counts().Matches(WorkLog)
            .ToDictionary(m => m.Groups[1].Value,
                m => (Done: int.Parse(m.Groups[2].Value), Open: int.Parse(m.Groups[3].Value)));

        Assert.That(WorkLog, Does.Not.Contain("| — |"), "every row is dated");
        Assert.That(done, Is.Unique);
        Assert.Multiple(() =>
        {
            foreach (string kind in new[] { "F", "FX", "CL" })
            {
                Assert.That(counts[kind].Done, Is.EqualTo(done.Count(id => Kind(id) == kind)), $"{kind} done");
                Assert.That(counts[kind].Open, Is.EqualTo(Open().Count(id => Kind(id) == kind)), $"{kind} open");
            }
        });
    }
}
