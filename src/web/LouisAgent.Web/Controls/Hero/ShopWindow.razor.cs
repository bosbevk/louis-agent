using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Controls.Hero;

/// <summary>
/// A shop front any site can draw: the shop's name on a sign, a framed window under it that the theme lights, and
/// whatever the page puts inside, such as the site's guide answering. A quiet note may stand under the window. It
/// holds no words of its own, so the site gives every word it shows.
/// </summary>
/// <remarks>
/// Template Method, in Razor (Gang of Four), as <see cref="SiteHero"/> is: the frame, the sign and the light are
/// fixed here, and the page fills the one step that differs, what stands in the window, through a slot the compiler
/// checks. Without it each site would draw its own window, and the lit card a theme gives would drift from page to
/// page.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0125-a-site-is-configured-framework-components.md">ADR 0125: a site is configured framework components</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0124-a-sites-look-is-a-theme-and-a-style.md">ADR 0124: a site's look is a theme and a style</seealso>
/// <seealso href="https://refactoring.guru/design-patterns/template-method">Template Method (Refactoring.Guru)</seealso>
public partial class ShopWindow
{
    /// <summary>The shop's name, on the sign over the window.</summary>
    [Parameter, EditorRequired] public string Sign { get; set; } = "";

    /// <summary>What a screen reader calls the window, since the sign alone may not say what is in it.</summary>
    [Parameter, EditorRequired] public string Label { get; set; } = "";

    /// <summary>A quiet line under the window, such as how to use what is in it; none for none.</summary>
    [Parameter] public string? Note { get; set; }

    /// <summary>The site's own classes for the window's look, after the window's own; none for none.</summary>
    [Parameter] public string? Class { get; set; }

    /// <summary>What the page puts inside the window.</summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }
}
