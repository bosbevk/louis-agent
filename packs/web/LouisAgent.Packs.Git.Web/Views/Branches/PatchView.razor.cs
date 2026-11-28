using LouisAgent.Packs.Git.Web.Changes;
using LouisAgent.Packs.Git.Web.Views.Changes;
using LouisAgent.Web.Controls.Workspace;
using Microsoft.AspNetCore.Components;

namespace LouisAgent.Packs.Git.Web.Views.Branches;

/// <summary>A patch across several files, as a section per file.</summary>
public partial class PatchView
{
    /// <summary>The patch, as git writes it.</summary>
    [Parameter, EditorRequired] public string Diff { get; set; } = "";

    /// <summary>Whether the patch was cut short.</summary>
    [Parameter] public bool Truncated { get; set; }

    private string? _parsed;
    private List<(PatchFile File, List<DiffLine> Lines)> _files = [];

    /// <summary>What happened to a file, such as renamed, before its counts; nothing for a plain change.</summary>
    private static string StatusOf(PatchFile file) => file.Status is null ? "" : $"{file.Status} · ";

    /// <summary>How many lines a file gains.</summary>
    private static string AddedOf(PatchFile file) => $"+{file.Added}";

    /// <summary>How many lines a file loses.</summary>
    private static string RemovedOf(PatchFile file) => $"−{file.Removed}";

    /// <summary>Splits the patch only when a new one comes in, not on every draw.</summary>
    protected override void OnParametersSet()
    {
        if (ReferenceEquals(_parsed, Diff)) return;
        _parsed = Diff;
        _files = [.. Patch.Split(Diff).Select(file => (file, DiffRowLines.Of(file.Rows)))];
    }
}
