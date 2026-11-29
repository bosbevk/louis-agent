namespace LouisAgent.Web.Tests.Rules.Styles.Surfaces.Fields;

/// <summary>
/// A field's box has the corner its theme draws (FX264, Louis's pick, "Box takes the theme's corner"): the box reads
/// the theme's name for a field's corner, so its focus ring follows the same shape as the theme's drawing. Glass
/// draws a field as a pill, and the ring round a box with a small corner stood out past the pill's ends. A box of
/// several lines keeps the small corner, since a pill's round ends would cut into its first line.
/// </summary>
/// <remarks>Plain string checks on the sheets, their spaces and line ends folded to one space (ADR 0057).</remarks>
public class AFieldsCornerIsTheThemesTests
{
    /// <summary>The name a theme sets a field's corner under.</summary>
    private const string Corner = "--web-field-radius";

    /// <summary>A sheet under the web folder, every run of spaces and line ends as one space.</summary>
    private static string Sheet(string path) => string.Join(' ', File.ReadAllText(Path.Combine(TestPaths.RepoRoot,
            "src/web", path))
        .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    /// <summary>The box reads the theme's corner, and a box of several lines keeps the small one.</summary>
    [Test]
    public void TheBox_ReadsTheThemesCorner_AndSeveralLinesKeepTheSmallOne()
    {
        string fields = Sheet("LouisAgent.Web/Styles/web/base/_fields.scss");

        Assert.Multiple(() =>
        {
            Assert.That(fields, Does.Contain($"border-radius: var({Corner});"));
            Assert.That(fields, Does.Contain("textarea.field-box { border-radius: var(--bs-border-radius);"));
        });
    }

    /// <summary>The framework's own corner for a field is the one a box had before a theme could set it.</summary>
    [Test]
    public void WithNoTheme_AFieldsCornerIsTheSmallOneItHad() =>
        Assert.That(Sheet("LouisAgent.Web/Styles/web/settings/_surfaces.scss"),
            Does.Contain($"{Corner}: var(--bs-border-radius);"));

    /// <summary>
    /// Glass draws a field as a pill, so its box is one; flat draws none, and keeps the small corner.
    /// </summary>
    [TestCase("theme-glass/_light.scss", "var(--web-pill-radius)")]
    [TestCase("theme-glass/_dark.scss", "var(--web-pill-radius)")]
    [TestCase("theme-flat/_light.scss", "var(--bs-border-radius)")]
    [TestCase("theme-flat/_dark.scss", "var(--bs-border-radius)")]
    public void EachTheme_SetsTheCornerItDraws(string sheet, string corner) =>
        Assert.That(Sheet($"LouisAgent.Web.Themes/Styles/{sheet}"), Does.Contain($"{Corner}: {corner};"));
}
