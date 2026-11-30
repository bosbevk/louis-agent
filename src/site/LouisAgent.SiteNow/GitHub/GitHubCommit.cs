using LouisAgent.SiteNow.Reading.Commits;

namespace LouisAgent.SiteNow.GitHub;

/// <summary>
/// One commit as GitHub's list of commits writes it, with only the part we read: the commit itself, which holds its
/// message and who committed it when.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0041-json-through-records-by-hand-only-for-bytes.md">ADR 0041: JSON through records</seealso>
/// <seealso href="https://docs.github.com/en/rest/commits/commits#list-commits">GitHub's REST API: list commits</seealso>
public sealed record GitHubCommit(GitHubCommitDetail Commit)
{
    /// <summary>
    /// The commit as the page needs it: its subject is the message's first line, and its day the day it was
    /// committed, in UTC. A commit that came in through a merge keeps the day it was made on its branch, the day the
    /// work was done.
    /// </summary>
    public Commit ToCommit() =>
        new(Commit.Message.Split('\n')[0].TrimEnd('\r'), DateOnly.FromDateTime(Commit.Committer.Date.UtcDateTime));
}
