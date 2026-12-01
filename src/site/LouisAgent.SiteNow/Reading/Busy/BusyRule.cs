using LouisAgent.SiteNow.Reading.Commits;
using LouisAgent.SiteNow.Reading.Roadmap;
using LouisAgent.SiteNow.Reading.Todo;
using LouisAgent.SiteNow.Reading.WorkLog;
using LouisAgent.Web.Now;

namespace LouisAgent.SiteNow.Reading.Busy;

/// <summary>
/// Says what we are busy with: the roadmap's current milestone, the items its work left names, each as its open TODO
/// row, in the roadmap's order. Each carries the last day it was worked on in the three weeks, when it was, and how
/// many of the children its row says it has are in.
/// </summary>
/// <remarks>
/// It puts the four readers together and holds the one rule between them, so each reader stays a plain function on
/// its own source. The roadmap says what is planned and in what order; the TODO says what each item is; the work log
/// and the commits say when it was last worked on. An id folds to the row that holds it, so F41.2 is F41's work and
/// each row comes once, and an item the TODO no longer holds is left out. A commit for F169.7 counts for F169 because
/// the id says F169.7 is one of F169's parts, never by how the text starts, so F16 never takes F169's work.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0123-ask-the-type.md">ADR 0123: ask the type</seealso>
public static class BusyRule
{
    /// <summary>
    /// Finds the current milestone's work, in the roadmap's order. Parts in counts the row's own children with a row
    /// anywhere in the work log, not only in the last three weeks, and only when the row says how many children it
    /// has.
    /// </summary>
    public static IReadOnlyList<BusyItem> Find(string todo, string workLog, string roadmap,
        IEnumerable<Commit> commits, DateOnly today)
    {
        var recent = RecentDays.For(today);
        var logged = WorkLogReader.Rows(workLog);
        var landed = logged.Select(row => KeyValuePair.Create(row.Id, row.Day));

        // Every day in the three weeks that something landed or was committed, with the item it was for.
        var worked = landed.Concat(CommitScopes.Read(commits)).Where(work => recent.Holds(work.Value)).ToList();
        var done = logged.Select(row => row.Id).ToHashSet();
        var open = TodoReader.Read(todo);

        return
        [
            .. RoadmapReader.CurrentWork(roadmap)
                .Select(id => open.FirstOrDefault(row => row.Id.Holds(id)))
                .OfType<OpenRow>()
                .DistinctBy(row => row.Id)
                .Select(row => Busy(row, worked, done))
        ];
    }

    /// <summary>
    /// The row as a busy item, with the last day anything was done for it in the three weeks, or none when nothing
    /// was.
    /// </summary>
    private static BusyItem Busy(OpenRow row, IReadOnlyList<KeyValuePair<ItemId, DateOnly>> worked,
        IReadOnlySet<ItemId> done)
    {
        var days = worked.Where(work => row.Id.Holds(work.Key)).Select(work => (DateOnly?)work.Value);
        var lastWorkedOn = days.Max();

        // Only a row that says how many children it has counts any in, so a bar never measures against a part list.
        int partsIn = row.Children > 0 ? done.Count(row.Id.HasChild) : 0;
        return new BusyItem(row.Id.Text, row.Headline, lastWorkedOn, partsIn, row.Children, row.Phase);
    }
}
