using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Controls.Links;

/// <summary>
/// The way back from a page, such as Evals, then an eval, then this run: each <see cref="Crumb"/> a link to where it
/// names, the last one the page itself, a slash between them.
/// </summary>
/// <remarks>
/// Composite, as the menus are: the trail holds its crumbs as children, so a crumb's words can be whatever the page
/// knows, read or not yet read.
/// </remarks>
public partial class Breadcrumbs
{
    /// <summary>The crumbs, from the furthest back to this page.</summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }

    /// <summary>The page's name for the trail, so a page or a test can find it; none for none.</summary>
    [Parameter] public string? Part { get; set; }
}
