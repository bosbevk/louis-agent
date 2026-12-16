using LouisAgent.SiteNow.Reading;
using LouisAgent.SiteNow.Reading.Commits;
using LouisAgent.Web.Now;
using LouisAgent.Web.Now.Phases;

namespace LouisAgent.SiteNow.Reading.Planning;

/// <summary>
/// A typed snapshot of the published GitHub work feed. It contains work rows and roadmap milestones from one read, so the report uses one consistent read.
/// </summary>
public sealed record PlanningCopy(
    IReadOnlyList<PlanningWorkItem> Work,
    IReadOnlyList<PlanningMilestone> Milestones)
{
    /// <summary>Builds the public report from the Planning snapshot and recent public GitHub commits.</summary>
    public NowReport ToReport(IEnumerable<Commit> commits, DateTimeOffset readAt)
    {
        var today = DateOnly.FromDateTime(readAt.UtcDateTime);
        var recent = RecentDays.For(today);
        var done = Work.Where(item => item.Status.Equals("Done", StringComparison.OrdinalIgnoreCase)
                                      && item.CompletedOn is not null).ToList();
        var landed = done.Select(item => KeyValuePair.Create(item.Id, item.CompletedOn!.Value));
        var worked = landed.Concat(CommitScopes.Read(commits))
            .Where(entry => recent.Holds(entry.Value)).ToList();

        var recentDone = done.Where(item => recent.Holds(item.CompletedOn!.Value)).ToList();
        var visible = recentDone.Where(item => !recentDone.Any(other => item.Id.HasPart(other.Id)));
        var shipped = visible.GroupBy(item => item.CompletedOn!.Value)
            .OrderByDescending(day => day.Key)
            .Select(day => new ShippedDay(day.Key,
                [
                    .. day.Where(item => !item.Id.IsFix).Select(Shipped),
                    .. day.Where(item => item.Id.IsFix).Take(2).Select(Shipped)
                ],
                day.Count(item => item.Id.IsFix)))
            .ToArray();

        var orderedMilestones = Milestones.OrderBy(milestone => milestone.Number).ToArray();
        var current = orderedMilestones.FirstOrDefault(milestone =>
            IsStatus(milestone.Status, "In progress"));
        var future = orderedMilestones
            .Where(milestone => (IsStatus(milestone.Status, "Not started") ||
                                 IsStatus(milestone.Status, "In progress")) &&
                                (current is null || milestone.Number > current.Number))
            .Select(milestone => milestone.ToPublic()).ToArray();
        var open = Work.Where(item => IsStatus(item.Status, "Not started") ||
                                      IsStatus(item.Status, "In progress")).ToList();
        var busy = current is null
            ? Array.Empty<BusyItem>()
            : Busy(current, open, done, worked);

        return new NowReport(readAt, busy, shipped,
            future)
        { CurrentMilestone = current?.ToPublic() };
    }

    /// <summary>Checks a Planning status without treating an unknown value as one of the known states.</summary>
    private static bool IsStatus(string actual, string expected) =>
        actual.Equals(expected, StringComparison.OrdinalIgnoreCase);

    /// <summary>Maps the current milestone's ordered source references to exact or nearest ancestor open tasks.</summary>
    private static IReadOnlyList<BusyItem> Busy(PlanningMilestone milestone, IReadOnlyList<PlanningWorkItem> open,
        IReadOnlyList<PlanningWorkItem> done, IReadOnlyList<KeyValuePair<ItemId, DateOnly>> worked)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var result = new List<BusyItem>();
        foreach (var reference in milestone.WorkIds)
        {
            var row = open.Where(item => item.Id.Holds(reference))
                .OrderByDescending(item => item.Id.Text.Length)
                .FirstOrDefault();
            if (row is null || !seen.Add(row.Id.Text)) continue;

            var days = worked.Where(item => row.Id.Holds(item.Key)).Select(item => (DateOnly?)item.Value);
            var childrenIn = row.Children > 0 ? done.Count(item => row.Id.HasChild(item.Id)) : 0;
            result.Add(new BusyItem(row.Id.Text, row.Headline, days.Max(), childrenIn, row.Children, row.Phase,
                row.Detail));
        }

        return result;
    }

    private static ShippedItem Shipped(PlanningWorkItem item) =>
        new(item.Id.Text, item.Headline, item.Detail, item.Id.IsFix);
}

/// <summary>One feature, fix, or cleanup task as recorded in Planning.</summary>
public sealed record PlanningWorkItem(
    ItemId Id,
    string Name,
    string Status,
    DateOnly? CompletedOn,
    int Children,
    WorkPhase? Phase,
    string? Detail = null)
{
    /// <summary>The short heading shown on the /now page.</summary>
    public string Headline
    {
        get
        {
            int separator = Name.IndexOf(" · ", StringComparison.Ordinal);
            string words = separator >= 0 ? Name[(separator + 3)..] : Name;
            return HeadlineReader.Read(words);
        }
    }
}

/// <summary>One ordered milestone row from the ROADMAP table, stored as a Planning task of kind Milestone.</summary>
public sealed record PlanningMilestone(
    int Number,
    string Name,
    string Status,
    string Expected,
    IReadOnlyList<ItemId> WorkIds,
    string? Detail = null)
{
    /// <summary>The milestone as the public report shows it.</summary>
    public Milestone ToPublic() => new(Number, Name, Expected, Detail);
}
