using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Controls.Menu;

/// <summary>
/// One page of a <see cref="PageMenuGroup"/>: its link, marked for a screen reader too when it is being read.
/// </summary>
public partial class PageMenuLink
{
    /// <summary>The page's title.</summary>
    [Parameter, EditorRequired] public string Text { get; set; } = "";

    /// <summary>Where the page is.</summary>
    [Parameter, EditorRequired] public string Href { get; set; } = "";

    /// <summary>Whether it is the page being read.</summary>
    [Parameter] public bool Current { get; set; }
}
