using LouisAgent.Web.Testing.Styles.Sheets;

namespace LouisAgent.Web.Tests.Rules.Styles.Surfaces.Presses;

/// <summary>
/// A theme may hang a button (F185.1 step 3, Louis's pick, "A, two lines as a value", 2026-11-29): the space just
/// above a button is drawn from one name, <c>--web-press-hang</c>, which holds a CSS background, so a theme such as
/// After hours can draw two thin strings there with no picture file. The framework's own value is <c>none</c>, and
/// glass, flat and retro say <c>none</c> too, so no page looks different.
/// </summary>
/// <remarks>Plain string checks on the sheets, their spaces and line ends folded to one space (ADR 0057).</remarks>
public class APressHangsFromTheThemeTests
{
    /// <summary>The name a theme sets what hangs above a button under.</summary>
    private const string Hang = "--web-press-hang";

    /// <summary>The surface tool's presses, which draw it, since no sheet paints a surface by hand.</summary>
    private static string Presses() =>
        FoldedSheet.Read("src/web/LouisAgent.Web/Styles/web/tools/surface/_presses.scss");

    /// <summary>The button's element sheet, folded.</summary>
    private static string Elements() => FoldedSheet.Read("src/web/LouisAgent.Web/Styles/web/base/_elements.scss");

    /// <summary>A button draws the space above it from the theme's name, and never catches a click.</summary>
    [Test]
    public void TheButton_DrawsTheSpaceAboveItFromTheThemesName_AndNeverCatchesAClick()
    {
        const string button =
            ".btn { position: relative; @include surface.focus-drawn(); @include surface.press-hang(); }";
        string hang = FoldedSheet.Mixin(Presses(), "@mixin press-hang() { &::before {");

        Assert.Multiple(() =>
        {
            Assert.That(Elements(), Does.Contain(button));
            Assert.That(hang, Does.Contain("pointer-events: none;"));
            Assert.That(hang, Does.Contain($"background: var({Hang});"));
        });
    }

    /// <summary>The strings of a filled button take the fill's colour, so they match it.</summary>
    [Test]
    public void AFilledButtonsStrings_TakeTheFillsColour()
    {
        Assert.Multiple(() =>
        {
            Assert.That(Elements(), Does.Contain(".btn-fill, .btn-solid { @include surface.press-hang-fill(); }"));
            Assert.That(Presses(),
                Does.Contain("@mixin press-hang-fill() { &::before { color: var(--web-press-fill); } }"));
        });
    }

    /// <summary>With no theme, nothing hangs above a button.</summary>
    [Test]
    public void WithNoTheme_NothingHangsAboveAButton() =>
        Assert.That(FoldedSheet.Read("src/web/LouisAgent.Web/Styles/web/settings/_surfaces.scss"),
            Does.Contain($"{Hang}: none;"));

    /// <summary>Glass, flat and retro hang nothing, so each sets <c>none</c>.</summary>
    [TestCase("src/web/LouisAgent.Web.Themes/Styles/theme-glass/_light.scss")]
    [TestCase("src/web/LouisAgent.Web.Themes/Styles/theme-glass/_dark.scss")]
    [TestCase("src/web/LouisAgent.Web.Themes/Styles/theme-flat/_light.scss")]
    [TestCase("src/web/LouisAgent.Web.Themes/Styles/theme-flat/_dark.scss")]
    [TestCase("demos/louis-agent/web/LouisAgent.CodeReview/Styles/retro/_light.scss")]
    [TestCase("demos/louis-agent/web/LouisAgent.CodeReview/Styles/retro/_dark.scss")]
    public void EachTheme_SaysNone(string sheet) =>
        Assert.That(FoldedSheet.Read(sheet), Does.Contain($"{Hang}: none;"));
}
