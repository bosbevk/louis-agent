using LouisAgent.Web.Components.Areas;
using LouisAgent.Web.Components.Areas.Themes;

namespace LouisAgent.Web.Themes.AfterHours;

/// <summary>
/// The After hours theme (F185.1): its id and name, and the area a site names to wear it, <c>.AfterHours()</c>. The
/// look itself is its sheets of values, one block for each style; this class only tells the site the theme is there.
/// The area registers nothing and brings no pages.
/// </summary>
/// <remarks>
/// An extension on the framework's <see cref="SiteAreasBuilder"/>, from the themes project, since the framework's web
/// can't name a theme (dependencies point one way), as glass and flat do.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0124-a-sites-look-is-a-theme-and-a-style.md">ADR 0124: a site's look is a theme and a style</seealso>
public static class AfterHoursTheme
{
    /// <summary>What the area is called among a site's areas.</summary>
    public const string AreaName = "theme-after-hours";

    /// <summary>The theme: <c>after-hours</c> in the page and its stylesheet, After hours on the switch.</summary>
    public static readonly SiteTheme Theme = new("after-hours", "After hours");

    /// <summary>The After hours theme, for a site to wear; the first theme a site names is its default.</summary>
    public static SiteAreasBuilder AfterHours(this SiteAreasBuilder areas)
    {
        var afterHours = new SiteArea(AreaName, _ => { }, [], Theme: Theme);
        return areas.Add(afterHours);
    }
}
