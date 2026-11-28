using LouisAgent.Packs.Git.Web.Branches;
using LouisAgent.Packs.Git.Web.Branches.Records;
using static LouisAgent.Packs.Git.Web.Branches.GitHistory;
using Microsoft.AspNetCore.Components;

namespace LouisAgent.Packs.Git.Web.Views.Branches;

/// <summary>The Branches tab: every branch and the commit log, from the shared history.</summary>
public partial class BranchesPanel : IDisposable
{
    /// <summary>The key of the branch or commit open in the viewer, marked in its list.</summary>
    [Parameter] public string? OpenKey { get; set; }

    /// <summary>Opens the branch named.</summary>
    [Parameter] public EventCallback<string> OnOpenBranch { get; set; }

    /// <summary>Opens the commit with this sha.</summary>
    [Parameter] public EventCallback<string> OnOpenCommit { get; set; }

    /// <summary>The checked-out branch, or a wait while it is read.</summary>
    private string CurrentTitle => $"⎇ {History.Branches?.Current ?? "…"}";

    /// <summary>How many more branch actions wait their turn.</summary>
    private string QueuedText => $"{History.QueuedCount} more queued…";

    /// <summary>That no branch waits to be merged into the current one.</summary>
    private static string NothingToMerge(string current) => $"Nothing to merge into {current}.";

    /// <summary>What a merge's press does, named for where it goes.</summary>
    private static string MergeTitle(string current) => $"Merge into {current}";

    /// <summary>How many commits a branch would merge, and its last one's subject.</summary>
    private static string AheadOf(GitBranch branch) =>
        $"{branch.Ahead} commit{(branch.Ahead == 1 ? "" : "s")} · {branch.Subject}";

    /// <summary>A merged branch, ticked.</summary>
    private static string MergedName(GitBranch branch) => $"✓ {branch.Name}";

    /// <summary>A merge's press: Merge, or how far its turn has come.</summary>
    private static string MergeText((BranchAction Action, bool Running)? pending) => pending switch
    {
        null => "Merge",
        { Running: true } => "Merging…",
        _ => "Queued"
    };

    /// <summary>A delete's turn: going now, or waiting.</summary>
    private static string DeletingText((BranchAction Action, bool Running)? pending) =>
        pending is { Running: true } ? "deleting…" : "queued";

    /// <summary>A commit by its short sha and its subject.</summary>
    private static string NameOf(GitCommit commit) => $"{commit.ShortSha} {commit.Subject}";

    /// <summary>Who made a commit, how long ago, and the branches and tags on it.</summary>
    private static string DetailOf(GitCommit commit)
    {
        string refs = commit.Refs.Count == 0 ? "" : $" · {string.Join(" ", commit.Refs)}";
        return $"{commit.Author} · {RelativeTime.Ago(commit.Date)}{refs}";
    }

    /// <summary>The key the page uses to say this branch is the one open in the viewer.</summary>
    public static string BranchKey(string name) => $"b:{name}";

    /// <summary>The key the page uses to say this commit is the one open in the viewer.</summary>
    public static string CommitKey(string sha) => $"c:{sha}";

    /// <summary>Listens for changes, then fetches the branches and the log.</summary>
    protected override async Task OnInitializedAsync()
    {
        History.Changed += OnChanged;
        await History.RefreshAsync();
    }

    /// <summary>Whatever changed the history, draw it again.</summary>
    private void OnChanged() => InvokeAsync(StateHasChanged);

    /// <summary>Stops listening when the panel goes.</summary>
    public void Dispose() => History.Changed -= OnChanged;
}
