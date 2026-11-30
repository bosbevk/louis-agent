namespace LouisAgent.Site.Tests.Styles;

/// <summary>
/// The framework's site's stylesheet is Sass: <c>app.scss</c> lists the framework's rules and the three themes, so it
/// keeps no copy (F124), and of the site's own only the landing's street (F185.3). What's checked is what the build
/// really made.
/// </summary>
public class StylesheetTests
{
    /// <summary>The site's stylesheet.</summary>
    private static readonly SassStylesheet Css = SassStylesheet.Of("LouisAgent.Site");

    /// <summary>
    /// The site decides no look of its own but its street (FX162, Louis: "remove all custom css from .site we should
    /// just use the theme"; F185.3, his pick "A site partial, _street.scss"): it lists one partial of its own, the
    /// street behind the landing's hero, and no component of it has a sheet beside it.
    /// </summary>
    [Test]
    public void TheSite_HasNoStylesOfItsOwn_ButTheStreet()
    {
        string site = Path.Combine(TestPaths.RepoRoot, "src/site/LouisAgent.Site");
        var sheets = Directory.EnumerateFiles(site, "*.scss", SearchOption.AllDirectories)
            .Where(path => !path.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}") &&
                           !path.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}"))
            .Select(path => Path.GetRelativePath(site, path).Replace('\\', '/'))
            .ToList();

        Assert.Multiple(() =>
        {
            Assert.That(Css.Forwards(), Is.EqualTo(new[] { "landing/street" }));
            Assert.That(sheets.Order(), Is.EqualTo(new[] { "Styles/app.scss", "Styles/landing/_street.scss" }));
        });
    }

    /// <summary>
    /// The street behind the landing's hero follows the page's style (F185.3): the street at night in dark, at dusk
    /// in light, each a picture the browser finds from where the CSS sits.
    /// </summary>
    [TestCase("dark", "street-night.svg")]
    [TestCase("light", "street-dusk.svg")]
    public void TheStreet_FollowsTheStyle(string style, string picture)
    {
        string css = Css.Read();
        string selector = $":root[data-style={style}] .landing-street {{";
        int start = css.IndexOf(selector, StringComparison.Ordinal);
        Assert.That(start, Is.GreaterThanOrEqualTo(0), $"the build has a rule for {selector}");

        string rule = css[start..css.IndexOf('}', start)];
        var found = Css.Urls().Where(url => url.Url.EndsWith(picture, StringComparison.Ordinal)).ToList();
        Assert.Multiple(() =>
        {
            Assert.That(rule, Does.Contain($"images/landing/{picture}"));
            Assert.That(found, Is.Not.Empty, "the sheet points at the picture");
            Assert.That(found.Where(url => !File.Exists(url.Target)), Is.Empty, "the picture is on disk");
        });
    }

    /// <summary>Every partial of its own is on the list, and everything on the list is there.</summary>
    [Test]
    public void EveryPartial_IsOnTheList_AndEveryNameOnTheListIsThere() =>
        Assert.That(Css.Forwards().Order(), Is.EqualTo(Css.AreaFiles().Order()));

    /// <summary>It lists the framework's rules rather than keeping a copy, colours first.</summary>
    [Test]
    public void ItListsTheFrameworksRules_ColoursFirst()
    {
        Assert.That(Css.FrameworkForwards()[0], Is.EqualTo("web/settings/colours"));
        Assert.That(Css.FrameworkForwards(), Does.Contain("web/layout/shell").And.Contain("web/base/elements"));
        Assert.That(Css.FrameworkForwards().Where(partial => !File.Exists(Css.FrameworkPartial(partial))), Is.Empty);
    }

    /// <summary>
    /// The build holds each theme's values for each style, so the page's pick has something to turn on.
    /// </summary>
    [TestCase("glass", "dark")]
    [TestCase("glass", "light")]
    [TestCase("flat", "dark")]
    [TestCase("flat", "light")]
    [TestCase("after-hours", "dark")]
    [TestCase("after-hours", "light")]
    public void TheBuild_HoldsEachThemesValues(string theme, string style) =>
        Assert.That(Css.Read(), Does.Contain($":root[data-theme={theme}][data-style={style}]"));
    /// <summary>
    /// A long answer's box keeps its corner while it is typed in (FX202, Louis of the focused box: "it is too
    /// round"). The theme's focus drawing is a pill made for one line, so a long box's focus is its own: the box's
    /// corner, its faint wash, and an edge and ring in the brand's colour, with no drawing.
    /// </summary>
    [TestCase("textarea.form-input:focus")]
    [TestCase("textarea.offer-input:focus")]
    public void ALongBox_KeepsItsCorner_WhileItIsTypedIn(string selector)
    {
        string css = Css.Read();
        int start = css.IndexOf(selector + " {", StringComparison.Ordinal);
        Assert.That(start, Is.GreaterThanOrEqualTo(0), $"the build has a rule for {selector}");

        string rule = css[start..css.IndexOf('}', start)];
        Assert.Multiple(() =>
        {
            Assert.That(rule, Does.Contain("border-radius: 14px"));
            Assert.That(rule, Does.Contain("box-shadow: 0 0 0 3px"));
            Assert.That(rule, Does.Not.Contain("--web-art-field-focus"));
        });
    }
}
