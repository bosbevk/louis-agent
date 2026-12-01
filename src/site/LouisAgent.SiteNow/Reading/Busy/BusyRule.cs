using LouisAgent.SiteNow.Reading.Commits;
using LouisAgent.SiteNow.Reading.Roadmap;
using LouisAgent.SiteNow.Reading.Open;
using LouisAgent.SiteNow.Reading.WorkLog;
using LouisAgent.Web.Now;

namespace LouisAgent.SiteNow.Reading.Busy;

/// <summary>
/// Says what we are busy with: the roadmap's current work, each item as its open row in the work log, in the
/// roadmap's order, with the last day it was worked on and how many of its children are in.
/// </summary>
/// <remarks>
/// It puts the readers together and holds the one rule between them, so each reader stays a plain function on its
/// own source. An id folds to the row that holds it, by what the id says, so <c>F41.2</c> is <c>F41</c>'s work and
/// <c>F16</c> never takes <c>F169</c>'s.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0123-ask-the-type.md">ADR 0123: ask the type</seealso>
public static class BusyRule
{
    /// <summary>
    /// Finds the current milestone's work, in the roadmap's order. A row's children in are counted anywhere in the
    /// work log, and only when the row says how many it has.
    /// </summary>
    public static IReadOnlyList<BusyItem> Find(string workLog, string roadmap,
        IEnumerable<Commit> commits, DateOnly today)
    {
        var recent = RecentDays.For(today);
        var logged = WorkLogReader.Rows(workLog);
        var landed = logged.Select(row => KeyValuePair.Create(row.Id, row.Day));

        // Every day in the three weeks that something landed or was committed, with the item it was for.
        var worked = landed.Concat(CommitScopes.Read(commits)).Where(work => recent.Holds(work.Value)).ToList();
        var done = logged.Select(row => row.Id).ToHashSet();
        var open = OpenReader.Read(workLog);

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
