using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Controls.Site.Footer;

/// <summary>
/// A link in a site's footer: to a page of its own, or away to another site, which opens beside this one so the
/// visitor keeps their place.
/// </summary>
public partial class FooterLink
{
    /// <summary>Where it goes.</summary>
    [Parameter, EditorRequired] public string Href { get; set; } = "";

    /// <summary>Whether it goes away to another site.</summary>
    [Parameter] public bool Away { get; set; }

    /// <summary>What it says, and any mark before it.</summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }
}
