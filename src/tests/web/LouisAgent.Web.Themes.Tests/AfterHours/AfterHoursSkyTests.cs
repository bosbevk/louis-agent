using LouisAgent.Choices;
using LouisAgent.Web.Components.Areas.Themes;
using LouisAgent.Web.Testing.Styles;
using LouisAgent.Web.Themes.AfterHours;

namespace LouisAgent.Web.Themes.Tests.AfterHours;

/// <summary>
/// F185.1: behind every page in After hours lies the sky (Louis's pick "Sky only"), stars and a moon at night and a
/// pale sky at dusk, laid as glass lays its silk: a picture the themes project serves, named by the page's lights and
/// stretched to cover the screen, with its version in its address so a new sky is fetched again (FX189).
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0124-a-sites-look-is-a-theme-and-a-style.md">ADR 0124: a site's look is a theme and a style</seealso>
public class AfterHoursSkyTests
{
    /// <summary>Where a page finds the themes project's files, written from the site's root.</summary>
    private const string Served = "/_content/LouisAgent.Web.Themes/";

    /// <summary>
    /// The version the sky is at, in its address: a browser keeps a picture by its address for an hour, so a sky that
    /// changes takes a new one.
    /// </summary>
    private const int SkyVersion = 1;

    /// <summary>The themes project's served files on disk.</summary>
    private static readonly string Root = Path.Combine(TestPaths.RepoRoot, "src/web/LouisAgent.Web.Themes/wwwroot");

    /// <summary>What After hours lays behind the page in one style.</summary>
    private static string Lights(SiteStyle style) =>
        ThemeSheet.Values(CompiledThemes.Css(), AfterHoursTheme.Theme, style)["--web-page-lights"];

    /// <summary>The page's lights hold the style's sky, served by the project, laid over the whole screen.</summary>
    [TestCase(SiteStyle.Dark)]
    [TestCase(SiteStyle.Light)]
    public void ThePageBehind_IsTheSky(SiteStyle style) =>
        Assert.That(Lights(style),
            Is.EqualTo($"url(\"{Served}after-hours/{style.Wire()}/sky.svg?v={SkyVersion}\") center / cover no-repeat"));

    /// <summary>The sky each style names is there on disk, where the project serves it from.</summary>
    [TestCase(SiteStyle.Dark)]
    [TestCase(SiteStyle.Light)]
    public void TheSky_IsOnDisk(SiteStyle style) =>
        Assert.That(File.Exists(Path.Combine(Root, "after-hours", style.Wire(), "sky.svg")), Is.True,
            $"after-hours/{style.Wire()}/sky.svg is in the themes project's wwwroot");

    /// <summary>The sky's address carries its version, so a browser fetches a new sky again.</summary>
    [TestCase(SiteStyle.Dark)]
    [TestCase(SiteStyle.Light)]
    public void TheSky_CarriesItsVersion(SiteStyle style) =>
        Assert.That(Lights(style), Does.Contain($"sky.svg?v={SkyVersion}\""));
}
