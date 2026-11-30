namespace LouisAgent.Web.Components.Areas.Themes;

/// <summary>
/// What the C# side and the browser side agree on about a page's look: the two words the browser remembers the
/// visitor's pick under, the two attributes on the page's <c>&lt;html&gt;</c> that say which theme and style are on,
/// the style a first visit gets, and how a page asks for its style by the visitor's clock. <c>first-paint.js</c> and
/// the switch use the same names, and a test reads them from here so the two sides cannot drift.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0124-a-sites-look-is-a-theme-and-a-style.md">ADR 0124: a site's look is a theme and a style</seealso>
public static class SiteLook
{
    /// <summary>The word the browser keeps the visitor's theme under.</summary>
    public const string ThemeKey = "site.theme";

    /// <summary>The word the browser keeps the visitor's style under.</summary>
    public const string StyleKey = "site.style";

    /// <summary>The attribute on the page's <c>&lt;html&gt;</c> that names the theme that is on.</summary>
    public const string ThemeAttribute = "data-theme";

    /// <summary>The attribute on the page's <c>&lt;html&gt;</c> that names the style that is on.</summary>
    public const string StyleAttribute = "data-style";

    /// <summary>
    /// The attribute on the page's <c>&lt;html&gt;</c> that says what a visitor's style follows until they pick one.
    /// </summary>
    public const string StyleByAttribute = "data-style-by";

    /// <summary>What the page writes in <see cref="StyleByAttribute"/> when its style follows the visitor's clock.</summary>
    public const string ByClock = "clock";

    /// <summary>The hour on the visitor's clock from which a page that follows it opens dark: five in the afternoon.</summary>
    public const int NightFromHour = 17;

    /// <summary>The hour on the visitor's clock from which it opens light again: eight in the morning.</summary>
    public const int DayFromHour = 8;

    /// <summary>
    /// The style a first visit gets, whatever the device's own setting is, unless the page follows the visitor's
    /// clock.
    /// </summary>
    public static SiteStyle DefaultStyle => SiteStyle.Light;
}
