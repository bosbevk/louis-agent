using LouisAgent.Packs.Git.Web.Branches;
using LouisAgent.Packs.Git.Web.Branches.Records;
using Microsoft.AspNetCore.Components;

namespace LouisAgent.Packs.Git.Web.Views.Branches;

/// <summary>An open branch or commit: what's in it, and the buttons to merge or delete a branch.</summary>
public partial class HistoryViewer
{
    /// <summary>The branch open, or none when a commit is.</summary>
    [Parameter] public GitBranchDetail? Branch { get; set; }

    /// <summary>The commit open, or none when a branch is.</summary>
    [Parameter] public GitCommitDetail? Commit { get; set; }

    /// <summary>Whether git is busy, so nothing can be pressed again yet.</summary>
    [Parameter] public bool Busy { get; set; }

    /// <summary>Merges the branch named.</summary>
    [Parameter] public EventCallback<string> OnMerge { get; set; }

    /// <summary>Deletes the merged branch named.</summary>
    [Parameter] public EventCallback<string> OnDelete { get; set; }

    /// <summary>Opens the commit with this sha.</summary>
    [Parameter] public EventCallback<string> OnOpenCommit { get; set; }

    /// <summary>Closes what is open.</summary>
    [Parameter] public EventCallback OnClose { get; set; }

    /// <summary>A branch's title, its mark before its name.</summary>
    private static string TitleOf(GitBranchDetail branch) => $"⎇ {branch.Branch.Name}";

    /// <summary>The merge's press, naming where the branch goes.</summary>
    private static string MergeText(GitBranchDetail branch) => $"Merge into {branch.Into}";

    /// <summary>A commit by its short sha and its subject.</summary>
    private static string NameOf(GitCommit commit) => $"{commit.ShortSha} {commit.Subject}";

    /// <summary>Who made a commit, and how long ago.</summary>
    private static string DetailOf(GitCommit commit) => $"{commit.Author} · {RelativeTime.Ago(commit.Date)}";

    /// <summary>Whether a commit has a body beyond its subject line.</summary>
    private static bool HasBody(GitCommitDetail commit) =>
        commit.Body.Length > 0 && commit.Body.Trim() != commit.Commit.Subject;

    /// <summary>
    /// A branch's line: merged, or how many commits it would merge, how far its target moved on, and its last commit.
    /// </summary>
    private static string BranchMeta(GitBranchDetail detail)
    {
        var branch = detail.Branch;
        string commits = $"{branch.Ahead} commit{(branch.Ahead == 1 ? "" : "s")}";
        string state = branch.Merged ? $"merged into {detail.Into}" : $"{commits} to merge into {detail.Into}";
        string behind = !branch.Merged && branch.Behind > 0
            ? $" · {detail.Into} is {branch.Behind} ahead of where it started"
            : "";
        return $"{state}{behind} · last commit by {branch.Author}, {RelativeTime.Ago(branch.Date)}";
    }

    /// <summary>A commit's line: who and when, and whether it merged two lines of work.</summary>
    private static string CommitMeta(GitCommitDetail detail)
    {
        string merge = detail.Commit.IsMerge ? " · merge commit (diff against its first parent)" : "";
        return $"{detail.Commit.Author} · {RelativeTime.Ago(detail.Commit.Date)}{merge}";
    }
}
