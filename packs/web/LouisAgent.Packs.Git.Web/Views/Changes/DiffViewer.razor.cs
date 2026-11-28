using LouisAgent.Packs.Git.Web.Changes;
using LouisAgent.Web.Controls.Workspace;
using Microsoft.AspNetCore.Components;

namespace LouisAgent.Packs.Git.Web.Views.Changes;

/// <summary>One file's diff with its line numbers, and the buttons to stage, discard or review it.</summary>
public partial class DiffViewer
{
    /// <summary>The diff open.</summary>
    [Parameter, EditorRequired] public GitDiff Diff { get; set; } = default!;

    /// <summary>Whether git is busy, so nothing can be pressed again yet.</summary>
    [Parameter] public bool Busy { get; set; }

    /// <summary>Stages the file.</summary>
    [Parameter] public EventCallback OnStage { get; set; }

    /// <summary>Unstages the file.</summary>
    [Parameter] public EventCallback OnUnstage { get; set; }

    /// <summary>Throws the file's changes away, once Discard was confirmed.</summary>
    [Parameter] public EventCallback OnDiscard { get; set; }

    /// <summary>Asks the agent to review the file's changes.</summary>
    [Parameter] public EventCallback OnReview { get; set; }

    /// <summary>Closes the diff.</summary>
    [Parameter] public EventCallback OnClose { get; set; }

    private GitDiff? _parsed;
    private List<DiffLine> _lines = [];
    private int _added, _removed;

    /// <summary>Which side the diff is of: a new file, or staged or unstaged changes.</summary>
    private string Side => Diff switch
    {
        { Untracked: true } => "New file",
        { Staged: true } => "Staged changes",
        _ => "Unstaged changes"
    };

    /// <summary>How many lines the diff adds.</summary>
    private string AddedText => $"+{_added}";

    /// <summary>How many lines the diff removes.</summary>
    private string RemovedText => $"−{_removed}";

    /// <summary>That the diff was cut short, where it was.</summary>
    private string TruncatedText => Diff.Truncated ? " · diff truncated" : "";

    /// <summary>Parses the diff only when a new one comes in, not on every draw.</summary>
    protected override void OnParametersSet()
    {
        if (ReferenceEquals(_parsed, Diff)) return;
        _parsed = Diff;
        (var rows, _added, _removed) = UnifiedDiff.Parse(Diff.Diff);
        _lines = DiffRowLines.Of(rows);
    }
}
