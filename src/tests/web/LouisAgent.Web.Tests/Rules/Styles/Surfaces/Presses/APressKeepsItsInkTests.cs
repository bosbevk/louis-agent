using LouisAgent.Web.Testing.Styles.Sheets;

namespace LouisAgent.Web.Tests.Rules.Styles.Surfaces.Presses;

/// <summary>
/// A press keeps its words' colour under the pointer. A press is drawn on Bootstrap's <c>.btn</c>, whose own hover
/// rule takes its colour from a name a bare <c>.btn</c> never sets, so the browser falls back to the colour the
/// button inherits, the page's text. A link drawn as a press, such as an item of the menu's list, has a hover colour
/// of its own from the rail too. So the press says its ink again in its hover rule, where it outweighs both.
/// </summary>
/// <remarks>Plain string checks on the sheet, its spaces and line ends folded to one space (ADR 0057).</remarks>
public class APressKeepsItsInkTests
{
    /// <summary>The surface tool's presses, folded.</summary>
    private static string Presses() =>
        FoldedSheet.Read("src/web/LouisAgent.Web/Styles/web/tools/surface/_presses.scss");

    /// <summary>The press's hover rule says its ink, beside the fill it changes to.</summary>
    [Test]
    public void UnderThePointer_APressSaysItsInkAgain() =>
        Assert.That(Presses(), Does.Contain("&:hover:not(:disabled) { color: var(--web-press-ink); "
                                           + "@include drawn(press-hover, var(--web-press-hover-fill)); }"));
}
