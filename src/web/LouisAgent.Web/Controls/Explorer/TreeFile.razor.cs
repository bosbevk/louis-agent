using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Controls.Explorer;

/// <summary>
/// One file of a tree, set in past its folder's caret by how deep it is: pressed to open it, the open one marked;
/// a locked one, such as a file of secrets, only named, with a lock and why on a hover.
/// </summary>
public partial class TreeFile
{
    /// <summary>How far in a row is set for each level of depth, in pixels.</summary>
    private const int Indent = 14;

    /// <summary>How far in the top level's files are set, past a folder's caret, in pixels.</summary>
    private const int Edge = 20;

    /// <summary>The file's name.</summary>
    [Parameter, EditorRequired] public string Name { get; set; } = "";

    /// <summary>How deep it is, the top level 0.</summary>
    [Parameter] public int Depth { get; set; }

    /// <summary>Whether it is the one open.</summary>
    [Parameter] public bool Selected { get; set; }

    /// <summary>Whether it can't be opened.</summary>
    [Parameter] public bool Locked { get; set; }

    /// <summary>On a hover: its full path, or why it is locked.</summary>
    [Parameter] public string? Hint { get; set; }

    /// <summary>Told when the file is pressed, to open it.</summary>
    [Parameter] public EventCallback OnOpen { get; set; }

    /// <summary>The row's setting-in for its depth.</summary>
    private string Padding => $"padding-left:{Depth * Indent + Edge}px";
}
