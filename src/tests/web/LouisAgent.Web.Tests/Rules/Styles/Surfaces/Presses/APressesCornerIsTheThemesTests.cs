namespace LouisAgent.Web.Tests.Rules.Styles.Surfaces.Presses;

/// <summary>
/// A button's corner is the theme's (F185.1 step 2, Louis's pick, "Every button, a framework name", 2026-11-29, after
/// the way FX264 gave a field its corner): <c>.btn</c> reads the theme's name for a press's corner instead of writing
/// a pill, so a theme that wants a small corner, such as After hours, sets one value and no rule. The framework's own
/// value is the pill a button always was, and glass and flat set the pill too, so no page looks different.
/// </summary>
/// <remarks>Plain string checks on the sheets, their spaces and line ends folded to one space (ADR 0057).</remarks>
public class APressesCornerIsTheThemesTests
{
    /// <summary>The name a theme sets a button's corner under.</summary>
    private const string Corner = "--web-press-radius";

    /// <summary>A sheet under the web folder, every run of spaces and line ends as one space.</summary>
    private static string Sheet(string path) => string.Join(' ', File.ReadAllText(Path.Combine(TestPaths.RepoRoot,
            "src/web", path))
        .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    /// <summary>A button reads the theme's corner, and writes no pill of its own.</summary>
    [Test]
    public void TheButton_ReadsTheThemesCorner_AndWritesNoPill()
    {
        string elements = Sheet("LouisAgent.Web/Styles/web/base/_elements.scss");

        Assert.Multiple(() =>
        {
            Assert.That(elements, Does.Contain($"border-radius: var({Corner});"));
            Assert.That(elements, Does.Not.Contain("border-radius: 999px;"));
        });
    }

    /// <summary>The framework's own corner for a button is the pill it had before a theme could set it.</summary>
    [Test]
    public void WithNoTheme_AButtonsCornerIsThePillItHad() =>
        Assert.That(Sheet("LouisAgent.Web/Styles/web/settings/_surfaces.scss"),
            Does.Contain($"{Corner}: var(--web-pill-radius);"));

    /// <summary>Glass and flat both draw a button as a pill, so each sets it.</summary>
    [TestCase("theme-glass/_light.scss")]
    [TestCase("theme-glass/_dark.scss")]
    [TestCase("theme-flat/_light.scss")]
    [TestCase("theme-flat/_dark.scss")]
    public void EachTheme_SetsThePill(string sheet) =>
        Assert.That(Sheet($"LouisAgent.Web.Themes/Styles/{sheet}"),
            Does.Contain($"{Corner}: var(--web-pill-radius);"));
}
