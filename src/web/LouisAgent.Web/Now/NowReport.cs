namespace LouisAgent.Web.Now;

/// <summary>
/// What a site's /now page shows, as its host read it from the public work feed and recent GitHub commits: what we are busy with,
/// the milestone that work belongs to, what landed day by day, and the milestones after that one, with when it was read.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0040-records-for-values-classes-for-things.md">ADR 0040: records for values, classes for things</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0046-dates-are-utc.md">ADR 0046: dates are UTC</seealso>
public sealed record NowReport(
    DateTimeOffset ReadAt,
    IReadOnlyList<BusyItem> Busy,
    IReadOnlyList<ShippedDay> Shipped,
    IReadOnlyList<Milestone> Milestones)
{
    /// <summary>
    /// The milestone the busy work belongs to, which the busy heading names; none when the roadmap names none, and
    /// then the heading only says what we're busy with.
    /// </summary>
    public Milestone? CurrentMilestone { get; init; }

    /// <summary>Whether this report includes the recent GitHub activity used for its shipped section.</summary>
    public bool GitHubActivityAvailable { get; init; } = true;
}
