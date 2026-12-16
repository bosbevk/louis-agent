using System.Text.Json;
using LouisAgent.SiteNow.Reading;
using LouisAgent.SiteNow.Reading.Planning;
using LouisAgent.Testing;

namespace LouisAgent.SiteNow.Tests.Reading.Planning;

/// <summary>
/// The published work feed keeps up with the fixes' table and with itself, so a finished piece of work is never left
/// open on the /now page.
/// </summary>
public class PublicWorkTests
{
    /// <summary>The first fix the feed is held to; the fixes before it were never listed there.</summary>
    private const int FirstFixHeld = 308;

    /// <summary>The status a finished row has in the feed.</summary>
    private const string DoneStatus = "Done";

    /// <summary>What a finished fix's status starts with in the fixes' table.</summary>
    private const string TableDone = "done";

    /// <summary>Every finished fix from the first one held has its Done row in the feed.</summary>
    [Test]
    public void EveryFinishedFix_HasADoneRow()
    {
        string table = Path.Combine(TestPaths.RepoRoot, "src", "docs", "fixes", "README.md");
        var finished = FinishedFixes(File.ReadAllLines(table));

        var missing = FixesWithoutADoneRow(finished, ReadFeed());

        Assert.Multiple(() =>
        {
            Assert.That(finished, Is.Not.Empty, "The fixes' table gave no finished fix, so it was read wrongly.");
            Assert.That(missing, Is.Empty,
                $"Finished, with no Done row in public-work.json: {string.Join(", ", missing)}. Add or close each row.");
        });
    }

    /// <summary>An open row's note names no work that is already finished.</summary>
    [Test]
    public void AnOpenRowsNote_NamesNothingFinished()
    {
        var named = FinishedIdsNamedByOpenRows(ReadFeed());

        Assert.That(named, Is.Empty,
            $"An open row's Detail names finished work: {string.Join("; ", named)}. Say what is in by words, not its id.");
    }

    /// <summary>A finished fix with no Done row is reported, one with a Done row isn't.</summary>
    [Test]
    public void AFinishedFixWithNoDoneRow_IsReported()
    {
        string[] table = ["| ID | Fix | Status |", "|---|---|---|", "| FX400 | a | done |", "| FX401 | b | done |"];
        PlanningRow[] feed = [Row("FX400", DoneStatus), Row("FX401", "In progress")];

        var missing = FixesWithoutADoneRow(FinishedFixes(table), feed);

        Assert.That(missing.Select(id => id.Text), Is.EqualTo(new[] { "FX401" }));
    }

    /// <summary>Only a done fix from the first one held is asked for.</summary>
    [Test]
    public void AFixThatIsOpenOrOld_IsNotAsked()
    {
        string[] table = ["| FX400 | a | open |", "| FX307 | b | done |", "| FX308 | c | done, live |", "| notes |"];

        var finished = FinishedFixes(table);

        Assert.That(finished.Select(id => id.Text), Is.EqualTo(new[] { "FX308" }));
    }

    /// <summary>An open row that names finished work is reported, one that names open work isn't.</summary>
    [Test]
    public void AnOpenNoteNamingFinishedWork_IsReported()
    {
        PlanningRow[] feed =
        [
            Row("F1", DoneStatus),
            Row("F2", "In progress"),
            Row("F3", "In progress", "Waits on F1 and F2."),
            Row("F4", "Not started", "Waits on F2."),
            Row("F5", DoneStatus, "Came after F1.")
        ];

        var named = FinishedIdsNamedByOpenRows(feed);

        Assert.That(named, Is.EqualTo(new[] { "F3 names F1" }));
    }

    /// <summary>The published feed, every row as it is written.</summary>
    private static PlanningRow[] ReadFeed()
    {
        string path = Path.Combine(TestContext.CurrentContext.TestDirectory, "public-work.json");
        return JsonSerializer.Deserialize<PlanningRow[]>(File.ReadAllText(path), JsonSerializerOptions.Web)!;
    }

    /// <summary>A made-up row of the feed.</summary>
    private static PlanningRow Row(string id, string status, string? detail = null) =>
        new(id, id, status, "Fix", Detail: detail);

    /// <summary>The ids of the table's rows whose status is done, from the first fix held.</summary>
    private static List<ItemId> FinishedFixes(IEnumerable<string> lines)
    {
        var found = new List<ItemId>();
        foreach (string line in lines)
        {
            string[] cells = [.. line.Split('|').Select(cell => cell.Trim())];
            bool isDone = cells.Length > 3 && cells[3].StartsWith(TableDone, StringComparison.Ordinal);
            if (isDone && ItemId.TryParse(cells[1], out var id) && IsHeld(id)) found.Add(id);
        }

        return found;
    }

    /// <summary>A fix the feed must show: the first one held, or a later one.</summary>
    private static bool IsHeld(ItemId id) =>
        id.IsFix && int.TryParse(id.Text["FX".Length..], out int number) && number >= FirstFixHeld;

    /// <summary>The ids of the feed's finished rows.</summary>
    private static HashSet<ItemId> DoneIds(IEnumerable<PlanningRow> feed) =>
        [.. feed.Where(row => row.Status == DoneStatus).SelectMany(row => ItemId.AllIn(row.Id))];

    /// <summary>The finished fixes that the feed has no Done row for.</summary>
    private static List<ItemId> FixesWithoutADoneRow(IEnumerable<ItemId> finished, PlanningRow[] feed)
    {
        var done = DoneIds(feed);
        return [.. finished.Where(id => !done.Contains(id))];
    }

    /// <summary>The finished work that open rows still name in their Detail, each with the row that names it.</summary>
    private static List<string> FinishedIdsNamedByOpenRows(PlanningRow[] feed)
    {
        var done = DoneIds(feed);
        return
        [
            .. feed.Where(row => row.Status != DoneStatus)
                .SelectMany(row => ItemId.AllIn(row.Detail ?? "")
                    .Where(done.Contains)
                    .Select(id => $"{row.Id} names {id.Text}"))
        ];
    }
}
