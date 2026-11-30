using LouisAgent.Choices;
using LouisAgent.Web.Components.Areas.Themes;
using LouisAgent.Web.Testing.Styles;
using LouisAgent.Web.Themes.AfterHours;
using LouisAgent.Web.Themes.Flat;
using LouisAgent.Web.Themes.Glass;

namespace LouisAgent.Web.Themes.Tests;

/// <summary>
/// The words on a piece filled with an accent read on it, in every theme and each of its styles, at the 4.5 to 1
/// the web's guidelines ask of words. A demo's play button, the showroom's pill and the chip of the demo on screen
/// are filled with the demo's colour, run into its lighter shade. An accent is deep in a light style and light in a
/// dark one, so no one colour reads on it in both: a theme names the words' colour, <c>--web-on-accent</c>, beside
/// each style's accents.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0124-a-sites-look-is-a-theme-and-a-style.md">ADR 0124: a site's look is a theme and a style</seealso>
public class WordsOnAnAccentTests
{
    /// <summary>The theme's name for the words on a piece filled with an accent.</summary>
    private const string Words = "--web-on-accent";

    /// <summary>The colour a fill runs towards, and the words of the button on an offer's bar.</summary>
    private const string Bright = "--web-bright";

    /// <summary>How much of the accent its lighter shade keeps, as <c>glow.shade()</c> writes it.</summary>
    private const double ShadeShare = .5;

    /// <summary>The five accents a tile or a demo may wear.</summary>
    private static readonly string[] Accents = ["--bs-danger", "--web-ok", "--bs-info", "--bs-warning", "--web-purple"];

    /// <summary>Every theme the package holds.</summary>
    private static readonly SiteTheme[] Themes = [AfterHoursTheme.Theme, GlassTheme.Theme, FlatTheme.Theme];

    /// <summary>Both styles of a theme.</summary>
    private static readonly SiteStyle[] Styles = [SiteStyle.Dark, SiteStyle.Light];

    /// <summary>Each accent, in each style of each theme.</summary>
    private static IEnumerable<TestCaseData> OnAnAccent() =>
        from theme in Themes
        from style in Styles
        from accent in Accents
        select new TestCaseData(theme, style, accent).SetArgDisplayNames(theme.Id, style.Wire(), accent);

    /// <summary>Each style of each theme.</summary>
    private static IEnumerable<TestCaseData> InAStyle() =>
        from theme in Themes
        from style in Styles
        select new TestCaseData(theme, style).SetArgDisplayNames(theme.Id, style.Wire());

    /// <summary>
    /// The colour a theme gives a name in one style. Refused with its name when the style leaves it unset or it is
    /// no colour.
    /// </summary>
    private static string Colour(SiteTheme theme, SiteStyle style, string name)
    {
        string value = ThemeSheet.Values(CompiledThemes.Css(), theme, style).GetValueOrDefault(name, "");

        Assert.That(value, Does.StartWith("#"), $"{name} comes to a colour in {theme.Id}'s {style.Wire()} style");
        return value;
    }

    /// <summary>
    /// The words read on both ends of the fill: the accent itself, and the lighter shade the fill runs into.
    /// </summary>
    [TestCaseSource(nameof(OnAnAccent))]
    public void TheWordsOnAnAccent_ReadFromOneEndOfItsFillToTheOther(SiteTheme theme, SiteStyle style, string accent)
    {
        string words = Colour(theme, style, Words);
        string fill = Colour(theme, style, accent);
        string shade = Contrast.Blend(fill, ShadeShare, Colour(theme, style, Bright));

        Assert.Multiple(() =>
        {
            Assert.That(Contrast.Between(words, fill), Is.GreaterThanOrEqualTo(Contrast.ForWords),
                $"{Words} {words} on {accent} {fill}");
            Assert.That(Contrast.Between(words, shade), Is.GreaterThanOrEqualTo(Contrast.ForWords),
                $"{Words} {words} on {accent}'s lighter shade {shade}");
        });
    }

    /// <summary>
    /// The button on an offer's bar is filled with the bar's own words' colour and written in the brightest one, so
    /// its words read on it.
    /// </summary>
    [TestCaseSource(nameof(InAStyle))]
    public void TheButtonOnAnAccentsBar_ReadsOnItsFill(SiteTheme theme, SiteStyle style)
    {
        string words = Colour(theme, style, Bright);
        string fill = Colour(theme, style, Words);

        Assert.That(Contrast.Between(words, fill), Is.GreaterThanOrEqualTo(Contrast.ForWords),
            $"{Bright} {words} on {Words} {fill}");
    }
}
