using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Controls.Prose;

/// <summary>
/// A group of a part's pieces as a block, named by its part, such as the interests on a CV, so a test or a script can
/// find what it holds; it has no look of its own.
/// </summary>
public partial class PartGroup
{
    /// <summary>The group's name.</summary>
    [Parameter, EditorRequired] public string Part { get; set; } = "";

    /// <summary>What the group holds.</summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }
}
