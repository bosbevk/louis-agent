using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Controls.Layout;

/// <summary>
/// A page's top: its title, a line on what it is for, and its actions to the right. Not a page's meta, which is
/// <c>Meta/PageHead</c>.
/// </summary>
public partial class PageTop
{
    /// <summary>The page's title.</summary>
    [Parameter, EditorRequired] public string Title { get; set; } = "";

    /// <summary>What the page is for, under the title.</summary>
    [Parameter] public string? Lead { get; set; }

    /// <summary>The page's actions, such as an add and a reload.</summary>
    [Parameter] public RenderFragment? Actions { get; set; }
}
