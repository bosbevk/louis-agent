namespace LouisAgent.Web.Components.Areas.Themes;

/// <summary>
/// Says a site's style follows the visitor's clock until the visitor picks one: dark from five in the afternoon until
/// eight in the morning, light by day. The site registers it by naming it among its areas, and its page says the same
/// on its <c>&lt;html&gt;</c>, where the first paint reads it; a test holds the two together.
/// </summary>
/// <remarks>
/// A feature toggle kept as configuration in the site's composition root, the one place a site names its parts. It
/// carries nothing, since the hours are the framework's: being registered is the whole of what it says.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0124-a-sites-look-is-a-theme-and-a-style.md">ADR 0124: a site's look is a theme and a style</seealso>
/// <seealso href="https://martinfowler.com/articles/feature-toggles.html">Feature Toggles (Fowler's site)</seealso>
public sealed record StyleByClock;
