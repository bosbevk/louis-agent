using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Controls.Layout;

/// <summary>
/// One row of a list in a sidebar, such as a chat: its link, the row's actions beside it, and a mark while it is the
/// one open. While its name is being changed, the box for it stands where the link was.
/// </summary>
public partial class ItemRow
{
    /// <summary>Where the row's link goes; none leaves the link out, for the box that renames it.</summary>
    [Parameter] public string? Href { get; set; }

    /// <summary>The row's words, also its title for a hover, since a long one is cut short.</summary>
    [Parameter] public string Text { get; set; } = "";

    /// <summary>Whether this row is the one open.</summary>
    [Parameter] public bool Active { get; set; }

    /// <summary>What stands in the row instead of its link, such as the box that renames it.</summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }

    /// <summary>The row's actions, beside its link, such as its menu.</summary>
    [Parameter] public RenderFragment? Actions { get; set; }
}
