using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Controls.Workspace;

/// <summary>
/// A workspace tool's two halves: a list on the side, such as a file tree, beside what is open from it, one under
/// the other on a narrow screen.
/// </summary>
public partial class SplitView
{
    /// <summary>The list on the side.</summary>
    [Parameter] public RenderFragment? Side { get; set; }

    /// <summary>What is open from it.</summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }
}
