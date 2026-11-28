using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Controls.Explorer;

/// <summary>
/// One folder of a tree: its name behind a caret that says whether it is open, set in by how deep it is, and what
/// it holds under it once it is open, such as another tree loaded when it was first opened.
/// </summary>
public partial class TreeFolder
{
    /// <summary>How far in a row is set for each level of depth, in pixels.</summary>
    private const int Indent = 14;

    /// <summary>How far in the top level's rows are set, in pixels.</summary>
    private const int Edge = 6;

    /// <summary>The folder's name.</summary>
    [Parameter, EditorRequired] public string Name { get; set; } = "";

    /// <summary>How deep it is, the top level 0.</summary>
    [Parameter] public int Depth { get; set; }

    /// <summary>Whether it is open.</summary>
    [Parameter] public bool Open { get; set; }

    /// <summary>Told when the folder is pressed, to open or close it.</summary>
    [Parameter] public EventCallback OnToggle { get; set; }

    /// <summary>What it holds, drawn while it is open.</summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }

    /// <summary>The row's setting-in for its depth.</summary>
    private string Padding => $"padding-left:{Depth * Indent + Edge}px";
}
