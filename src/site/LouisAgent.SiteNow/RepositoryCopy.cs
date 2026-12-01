using LouisAgent.SiteNow.Reading;
using LouisAgent.SiteNow.Reading.Busy;
using LouisAgent.SiteNow.Reading.Commits;
using LouisAgent.SiteNow.Reading.Roadmap;
using LouisAgent.SiteNow.Reading.WorkLog;
using LouisAgent.Web.Now;

namespace LouisAgent.SiteNow;

/// <summary>
/// What was read from the repository in one round: the TODO, the work log and the roadmap as main holds them, and the
/// commits on main in the last three weeks. It turns itself into the report the page shows.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0040-records-for-values-classes-for-things.md">ADR 0040: records for values, classes for things</seealso>
public sealed record RepositoryCopy(string Todo, string WorkLog, string Roadmap, IReadOnlyList<Commit> Commits)
{
    /// <summary>
    /// The report as the readers make it from this copy, dated the moment it was read, its three weeks ending that
    /// day in UTC.
    /// </summary>
    public NowReport ToReport(DateTimeOffset readAt)
    {
        var today = DateOnly.FromDateTime(readAt.UtcDateTime);
        var busy = BusyRule.Find(Todo, WorkLog, Roadmap, Commits, today);
        return new NowReport(readAt, busy, WorkLogReader.Read(WorkLog, today), RoadmapReader.Read(Roadmap));
    }
}
