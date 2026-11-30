namespace LouisAgent.SiteNow.Reading.Commits;

/// <summary>
/// Turns commits into the last day each item had one, by the item each commit's scope names. A commit whose scope
/// names no item is left out.
/// </summary>
/// <remarks>
/// A pure function on the commits, which the host fills from GitHub, so it is tested with subjects written in the
/// test and no network.
/// </remarks>
public static class CommitScopes
{
    /// <summary>Reads each named item's latest day, whatever order the commits come in.</summary>
    public static IReadOnlyDictionary<ItemId, DateOnly> Read(IEnumerable<Commit> commits) =>
        commits
            .Where(commit => commit.Scope is not null)
            .GroupBy(commit => commit.Scope!)
            .ToDictionary(item => item.Key, item => item.Max(commit => commit.Day));
}
