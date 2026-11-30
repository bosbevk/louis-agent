using LouisAgent.Web.Testing.Styles.Sheets;

namespace LouisAgent.Web.Tests.Rules.Styles.Surfaces.Focus;

/// <summary>
/// A button or a switch the keyboard is on always shows where the keyboard is. A theme may draw its own ring round
/// such a piece, and the piece used to turn the browser's outline off for it. A theme that draws no ring then
/// showed nothing at all, and the piece looked as it does at rest. So the piece keeps the plain ring a link gets,
/// as thick as the theme says: a theme that draws its own ring says nothing thick, and every other theme the
/// framework's two pixels.
/// </summary>
/// <remarks>Plain string checks on the sheet, its spaces and line ends folded to one space (ADR 0057).</remarks>
/// <seealso href="https://www.w3.org/WAI/WCAG22/Understanding/focus-visible.html">WCAG 2.4.7: focus visible</seealso>
public class AFocusedPieceShowsARingTests
{
    /// <summary>The theme's name for how thick the plain ring is.</summary>
    private const string Thickness = "--web-plain-ring-width";

    /// <summary>The ring a link gets: the brand's colour, two pixels clear of the piece.</summary>
    private const string Ring = "@include lines.focus-ring(var(--bs-primary), 2px);";

    /// <summary>The surface tool's controls, folded.</summary>
    private static string Controls() =>
        FoldedSheet.Read("src/web/LouisAgent.Web/Styles/web/tools/surface/_controls.scss");

    /// <summary>The framework's own values for a surface, folded.</summary>
    private static string Surfaces() =>
        FoldedSheet.Read("src/web/LouisAgent.Web/Styles/web/settings/_surfaces.scss");

    /// <summary>
    /// With the keyboard on it, a piece whose ring a theme may draw shows the plain ring in the brand's colour, as
    /// thick as the theme says.
    /// </summary>
    [Test]
    public void WithTheKeyboardOnIt_APieceShowsThePlainRing_AsThickAsTheThemeSays() =>
        Assert.That(Controls(), Does.Contain($"&:focus-visible {{ {Ring} outline-width: var({Thickness}); }}"));

    /// <summary>No rule of a control turns the outline off, which leaves a theme with no drawing no ring.</summary>
    [Test]
    public void NoControl_TurnsTheOutlineOff() =>
        Assert.That(Controls(), Does.Not.Contain("outline: 0").And.Not.Contain("outline: none"));

    /// <summary>The framework lists the name with two pixels, so a site with no theme shows the ring.</summary>
    [Test]
    public void TheFramework_ListsTheThickness_AtTwoPixels() =>
        Assert.That(Surfaces(), Does.Contain($"{Thickness}: 2px;"));
}
