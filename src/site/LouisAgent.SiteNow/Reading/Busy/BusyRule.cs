using LouisAgent.SiteNow.Reading.Commits;
using LouisAgent.SiteNow.Reading.Todo;
using LouisAgent.SiteNow.Reading.WorkLog;
using LouisAgent.Web.Now;

namespace LouisAgent.SiteNow.Reading.Busy;

/// <summary>
/// Says what we are busy with: an open TODO row that, in the last three weeks, had one of its children land in the
/// work log, or a commit whose scope names it or one of its children. The newest work comes first, each with how
/// many of the parts it names are in.
/// </summary>
/// <remarks>
/// It puts the three readers together and holds the one rule between them, so each reader stays a plain function on
/// its own source. A commit for F169.7 counts for F169 because the id says F169.7 is one of F169's parts, never by
/// how the text starts, so F16 never takes F169's work.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0123-ask-the-type.md">ADR 0123: ask the type</seealso>
public static class BusyRule
{
    /// <summary>
    /// Finds the busy rows, newest work first. Parts in counts the named children with a row anywhere in the work
    /// log, not only in the last three weeks.
    /// </summary>
    public static IReadOnlyList<BusyItem> Find(string todo, string workLog, IEnumerable<Commit> commits,
        DateOnly today)
    {
        var recent = RecentDays.For(today);
        var logged = WorkLogReader.Rows(workLog);
        var landed = logged.Select(row => KeyValuePair.Create(row.Id, row.Day));

        // Every day in the three weeks that something landed or was committed, with the item it was for.
        var worked = landed.Concat(CommitScopes.Read(commits)).Where(work => recent.Holds(work.Value)).ToList();
        var done = logged.Select(row => row.Id).ToHashSet();

        return
        [
            .. TodoReader.Read(todo)
                .Select(row => BusyOrNot(row, worked, done))
                .OfType<BusyItem>()
                .OrderByDescending(item => item.LastWorkedOn)
        ];
    }

    /// <summary>The row as a busy item when anything was done for it in the three weeks, or nothing when not.</summary>
    private static BusyItem? BusyOrNot(OpenRow row, IReadOnlyList<KeyValuePair<ItemId, DateOnly>> worked,
        IReadOnlySet<ItemId> done)
    {
        var days = worked.Where(work => row.Id.Holds(work.Key)).Select(work => work.Value).ToList();
        if (days.Count == 0) return null;

        return new BusyItem(row.Id.Text, row.Headline, days.Max(), row.Parts.Count(done.Contains), row.Parts.Count);
    }
}
