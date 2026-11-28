using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Controls.Menu;

/// <summary>
/// A column of a site's pages under their groups, in reading order, each group a <see cref="PageMenuGroup"/> of
/// <see cref="PageMenuLink"/>s, the one being read marked; on a phone the groups run in one wrapping row.
/// </summary>
/// <remarks>
/// Composite, as the dropdown menus are (Louis's pick for them): the menu holds its groups and they hold their links
/// as children, so a page says what is open without the menu knowing how it was worked out.
/// </remarks>
public partial class PageMenu
{
    /// <summary>What the menu is, said to a screen reader.</summary>
    [Parameter, EditorRequired] public string Label { get; set; } = "";

    /// <summary>Its groups.</summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }
}
