using LouisAgent.Choices;
using LouisAgent.Web.Components.Areas.Themes;
using LouisAgent.Web.Testing.Styles;
using LouisAgent.Web.Themes.AfterHours;

namespace LouisAgent.Web.Themes.Tests.AfterHours;

/// <summary>
/// F185.1: each sheet of After hours, night and dusk, is one block that sets every name the framework sets, and a card
/// at night is a lit window: a bright fill with dark words (Louis's pick "A, lit windows"). Read from what the themes
/// project's build compiles.
/// </summary>
public class AfterHoursSheetTests
{
    /// <summary>The values After hours sets at night.</summary>
    private static IReadOnlyDictionary<string, string> Values() =>
        ThemeSheet.Values(CompiledThemes.Css(), AfterHoursTheme.Theme, SiteStyle.Dark);

    /// <summary>Each style's sheet is one block, so the values a test reads are all of them.</summary>
    [TestCase(SiteStyle.Dark)]
    [TestCase(SiteStyle.Light)]
    public void EachStylesSheet_IsOneBlock(SiteStyle style)
    {
        string css = CompiledThemes.Css();
        string block = $":root[data-theme={AfterHoursTheme.Theme.Id}][data-style={style.Wire()}]";

        Assert.That(css.Split(block).Length - 1, Is.EqualTo(1));
    }

    /// <summary>In each style, After hours leaves none of the framework's names unset.</summary>
    [TestCase(SiteStyle.Dark)]
    [TestCase(SiteStyle.Light)]
    public void EachStyle_SetsEveryNameTheFrameworkDoes(SiteStyle style)
    {
        string css = CompiledThemes.Css();
        var names = ThemeSheet.NamesToSet(css);
        Assert.That(names, Has.Count.GreaterThan(50), "the framework's names were read");

        Assert.That(ThemeSheet.Missing(css, AfterHoursTheme.Theme, style, names), Is.Empty);
    }

    /// <summary>
    /// A card is a lit window: a bright fill, and the words on it the dark ones, not the page's pale ones.
    /// </summary>
    [Test]
    public void ACard_IsBright_WithDarkWordsOnIt() => Assert.Multiple(() =>
    {
        var values = Values();
        Assert.That(values["--web-pane-fill"], Is.EqualTo("#f4f2ff"));
        Assert.That(values["--web-pane-edge"], Is.EqualTo("none"));
        Assert.That(values["--web-pane-ink"], Is.EqualTo("#110a40"));
        Assert.That(values["--web-pane-bright"], Is.EqualTo("#110a40"));
        Assert.That(values["--web-pane-text"], Is.EqualTo("#3d3670"));
        Assert.That(values["--web-pane-soft-text"], Is.EqualTo("#3d3670"));
        Assert.That(values["--web-pane-quiet-text"], Is.EqualTo("#3d3670"));
        Assert.That(values["--web-pane-faint-text"], Is.EqualTo("#55516e"));
        Assert.That(values["--web-pane-link"], Is.EqualTo("#3a22c4"));
        Assert.That(values["--web-pane-line"], Is.EqualTo("#cfc9ff"));
    });

    /// <summary>A card glows, and what floats takes the card's shadow.</summary>
    [Test]
    public void ACard_Glows_AndWhatFloatsTakesItsShadow() => Assert.Multiple(() =>
    {
        var values = Values();
        Assert.That(values["--web-pane-shadow"],
            Is.EqualTo("0 0 0 6px rgba(107, 77, 255, .16), 0 0 70px rgba(107, 77, 255, .32)"));
        Assert.That(values["--web-float-shadow"], Is.EqualTo("var(--web-pane-shadow)"));
    });

    /// <summary>The corners are small and square: a card, a window, a block and a field.</summary>
    [Test]
    public void TheCorners_AreSmall() => Assert.Multiple(() =>
    {
        var values = Values();
        Assert.That(values["--web-pane-radius"], Is.EqualTo("6px"));
        Assert.That(values["--web-window-radius"], Is.EqualTo("6px"));
        Assert.That(values["--web-block-radius"], Is.EqualTo("4px"));
        Assert.That(values["--web-field-radius"], Is.EqualTo("4px"));
    });

    /// <summary>The page is deep violet and its words are pale; the one colour stays Ultraviolet.</summary>
    [Test]
    public void ThePage_IsDeepViolet_WithPaleWords() => Assert.Multiple(() =>
    {
        var values = Values();
        Assert.That(values["--bs-body-bg"], Is.EqualTo("#07051c"));
        Assert.That(values["--bs-secondary-bg"], Is.EqualTo("#0d0930"));
        Assert.That(values["--bs-tertiary-bg"], Is.EqualTo("#0d0930"));
        Assert.That(values["--web-menu-bg"], Is.EqualTo("#0d0930"));
        Assert.That(values["--bs-border-color"], Is.EqualTo("#2a1f86"));
        Assert.That(values["--bs-emphasis-color"], Is.EqualTo("#f4f2ff"));
        Assert.That(values["--web-bright"], Is.EqualTo("#f4f2ff"));
        Assert.That(values["--bs-body-color"], Is.EqualTo("#c9c3f5"));
        Assert.That(values["--web-soft-text"], Is.EqualTo("#c9c3f5"));
        Assert.That(values["--bs-secondary-color"], Is.EqualTo("#c9c3f5"));
        Assert.That(values["--bs-tertiary-color"], Is.EqualTo("#9a93cf"));
        Assert.That(values["--bs-primary"], Is.EqualTo("#6b4dff"));
        Assert.That(values["--web-purple"], Is.EqualTo("#9282ff"));
    });

    /// <summary>
    /// A shop window's sign is a deep violet plate with pale words, at night and at dusk, as the mockup's guesthouse
    /// hangs it (Louis's pick "A new --web-sign name"): the brand's deep Ultraviolet step under its palest one.
    /// </summary>
    [TestCase(SiteStyle.Dark)]
    [TestCase(SiteStyle.Light)]
    public void AShopWindowsSign_IsADeepVioletPlate_WithPaleWords(SiteStyle style) => Assert.Multiple(() =>
    {
        var values = ThemeSheet.Values(CompiledThemes.Css(), AfterHoursTheme.Theme, style);
        Assert.That(values["--web-sign-fill"], Is.EqualTo("var(--web-violet-3)"));
        Assert.That(values["--web-sign-ink"], Is.EqualTo("var(--web-violet-0)"));
        Assert.That(values["--web-violet-3"], Is.EqualTo("#3a22c4"));
        Assert.That(values["--web-violet-0"], Is.EqualTo("#e2dfff"));
    });

    /// <summary>The bar, an inset and a chip sit on the page with a violet line.</summary>
    [Test]
    public void TheBar_TheInsetAndTheChip_HaveTheVioletLine() => Assert.Multiple(() =>
    {
        var values = Values();
        Assert.That(values["--web-bar-fill"], Is.EqualTo("#07051c"));
        Assert.That(values["--web-bar-edge"], Is.EqualTo("1px solid #2a1f86"));
        Assert.That(values["--web-inset-fill"], Is.EqualTo("#0d0930"));
        Assert.That(values["--web-inset-edge"], Is.EqualTo("1px solid #2a1f86"));
        Assert.That(values["--web-chip-fill"], Is.EqualTo("#0d0930"));
        Assert.That(values["--web-chip-edge"], Is.EqualTo("1px solid #2a1f86"));
    });

    /// <summary>
    /// The mark is flat's violet disc: the three marks are flat's files and no other drawing is named.
    /// </summary>
    [Test]
    public void TheMark_IsFlatsDisc()
    {
        var art = Values().Where(value => value.Key.StartsWith("--web-art-", StringComparison.Ordinal)).ToList();
        string[] marks = ["mark", "mark-ball", "mark-o"];

        var drawn = art.Where(name => name.Value != "none").ToDictionary(name => name.Key, name => name.Value);

        Assert.Multiple(() =>
        {
            Assert.That(art, Has.Count.GreaterThan(30), "the art names were read");
            Assert.That(drawn.Keys, Is.EquivalentTo(marks.Select(mark => $"--web-art-{mark}")));
            Assert.That(drawn.Values, Has.All.StartWith("url(\"/_content/LouisAgent.Web.Themes/flat/dark/"));
        });
    }
}
