using LouisAgent.Choices;
using LouisAgent.Web.Components.Areas.Themes;
using LouisAgent.Web.Testing.Styles;
using LouisAgent.Web.Themes.AfterHours;
using LouisAgent.Web.Themes.Flat;
using LouisAgent.Web.Themes.Glass;

namespace LouisAgent.Web.Themes.Tests;

/// <summary>
/// A button or a switch the keyboard is on shows a ring in every theme and each of its styles. A theme that draws
/// its own ring, as glass does, says the plain one is nothing thick, so the two never show together. A theme that
/// draws none shows the plain ring at two pixels, in the brand's colour, and that colour stands apart from the page
/// at the 3 to 1 the web's guidelines ask of a ring you must see.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0124-a-sites-look-is-a-theme-and-a-style.md">ADR 0124: a site's look is a theme and a style</seealso>
public class ThePlainRingTests
{
    /// <summary>The theme's name for how thick the plain ring is.</summary>
    private const string Thickness = "--web-plain-ring-width";

    /// <summary>The theme's name for its own drawing of the ring.</summary>
    private const string Drawing = "--web-art-focus-pill";

    /// <summary>What a theme sets a drawing to when it draws none.</summary>
    private const string NoDrawing = "none";

    /// <summary>The plain ring's thickness where a theme draws its own.</summary>
    private const string NothingThick = "0";

    /// <summary>The plain ring's thickness where a theme draws none.</summary>
    private const string TwoPixels = "2px";

    /// <summary>The brand's colour, which the plain ring is drawn in.</summary>
    private const string Brand = "--bs-primary";

    /// <summary>The page the ring is seen on.</summary>
    private const string Page = "--bs-body-bg";

    /// <summary>Every theme the package holds.</summary>
    private static readonly SiteTheme[] Themes = [AfterHoursTheme.Theme, GlassTheme.Theme, FlatTheme.Theme];

    /// <summary>Both styles of a theme.</summary>
    private static readonly SiteStyle[] Styles = [SiteStyle.Dark, SiteStyle.Light];

    /// <summary>Each style of each theme.</summary>
    private static IEnumerable<TestCaseData> InAStyle() =>
        from theme in Themes
        from style in Styles
        select new TestCaseData(theme, style).SetArgDisplayNames(theme.Id, style.Wire());

    /// <summary>Each style of each theme that draws no ring of its own, where the plain one shows.</summary>
    private static IEnumerable<TestCaseData> WhereThePlainRingShows() =>
        from theme in Themes
        where theme != GlassTheme.Theme
        from style in Styles
        select new TestCaseData(theme, style).SetArgDisplayNames(theme.Id, style.Wire());

    /// <summary>What a theme's block for one style sets, by name.</summary>
    private static IReadOnlyDictionary<string, string> Values(SiteTheme theme, SiteStyle style) =>
        ThemeSheet.Values(CompiledThemes.Css(), theme, style);

    /// <summary>A theme that draws its own ring shows no plain one, and a theme that draws none shows it.</summary>
    [TestCaseSource(nameof(InAStyle))]
    public void ATheme_DrawsItsOwnRing_OrShowsThePlainOne(SiteTheme theme, SiteStyle style)
    {
        var values = Values(theme, style);
        string expected = values[Drawing] == NoDrawing ? TwoPixels : NothingThick;

        Assert.That(values.GetValueOrDefault(Thickness, ""), Is.EqualTo(expected),
            $"{Thickness} in {theme.Id}'s {style.Wire()} style, whose {Drawing} is {values[Drawing]}");
    }

    /// <summary>Glass draws its ring, and flat and After hours show the plain one.</summary>
    [Test]
    public void OnlyGlass_DrawsItsOwnRing()
    {
        var drawing = from theme in Themes
                      where Styles.All(style => Values(theme, style)[Drawing] != NoDrawing)
                      select theme.Id;

        Assert.That(drawing, Is.EqualTo([GlassTheme.Theme.Id]));
    }

    /// <summary>Where the plain ring shows, the brand's colour stands apart from the page.</summary>
    [TestCaseSource(nameof(WhereThePlainRingShows))]
    public void ThePlainRing_StandsApartFromThePage(SiteTheme theme, SiteStyle style)
    {
        var values = Values(theme, style);

        Assert.That(Contrast.Between(values[Brand], values[Page]), Is.GreaterThanOrEqualTo(Contrast.ForARing),
            $"{Brand} {values[Brand]} on {Page} {values[Page]}");
    }
}
