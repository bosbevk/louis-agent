using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Controls.Workspace;

/// <summary>
/// One open file, diff or commit of a workspace tool: a header with its path, a quieter line about it and its
/// actions, over its body, in code's own colours.
/// </summary>
public partial class FileView
{
    /// <summary>What is open: a file's path, a branch, a commit.</summary>
    [Parameter, EditorRequired] public string Title { get; set; } = "";

    /// <summary>The title in full on a hover, where it is cut short; the title itself when none is given.</summary>
    [Parameter] public string? TitleHint { get; set; }

    /// <summary>The quieter line about it, such as its size or what changed; none for none.</summary>
    [Parameter] public RenderFragment? About { get; set; }

    /// <summary>Its actions, such as Ask the agent and Close.</summary>
    [Parameter] public RenderFragment? Actions { get; set; }

    /// <summary>Its body: the code, or the diff.</summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }

    /// <summary>Whether the body is a diff's lines, which scroll as one, rather than code beside its numbers.</summary>
    [Parameter] public bool Diff { get; set; }
}
