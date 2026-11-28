using LouisAgent.Packs.Git.Web.Changes;
using Microsoft.AspNetCore.Components;

namespace LouisAgent.Packs.Git.Web.Views.Changes;

/// <summary>
/// One group of the changed files, staged or not, each ticked to pick it and pressed to open its diff.
/// </summary>
public partial class ChangeGroup
{
    /// <summary>The group's title: Staged or Changes.</summary>
    [Parameter, EditorRequired] public string Title { get; set; } = "";

    /// <summary>Which side the group shows: the index (staged) or the working tree.</summary>
    [Parameter] public bool Staged { get; set; }

    /// <summary>The group's files.</summary>
    [Parameter, EditorRequired] public List<GitFile> Files { get; set; } = default!;

    /// <summary>The panel's selection, by <see cref="ChangesPanel.Key"/>; read here, changed by callback.</summary>
    [Parameter, EditorRequired] public IReadOnlySet<string> Selected { get; set; } = default!;

    /// <summary>The key of the diff open in the viewer, to mark its row.</summary>
    [Parameter] public string? OpenKey { get; set; }

    /// <summary>Told a file pressed, and whether as staged, to open its diff.</summary>
    [Parameter] public EventCallback<(GitFile File, bool Staged)> OnOpenDiff { get; set; }

    /// <summary>Told a file's key when its tick is pressed.</summary>
    [Parameter] public EventCallback<string> OnToggle { get; set; }

    /// <summary>The select-all box: true selects every file in the group, false clears them.</summary>
    [Parameter] public EventCallback<bool> OnToggleAll { get; set; }

    /// <summary>Whether every file of the group is picked.</summary>
    private bool AllPicked => Files.All(file => Selected.Contains(ChangesPanel.Key(file, Staged)));
}
