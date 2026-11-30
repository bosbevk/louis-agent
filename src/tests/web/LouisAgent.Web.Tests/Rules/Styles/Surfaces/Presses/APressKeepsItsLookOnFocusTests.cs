using LouisAgent.Web.Testing.Styles.Sheets;

namespace LouisAgent.Web.Tests.Rules.Styles.Surfaces.Presses;

/// <summary>
/// A button looks the same with the keyboard on it as it does at rest, and keeps its words while it is pressed.
/// A button is drawn on Bootstrap's <c>.btn</c>, whose own rules for the focused and the pressed button take the
/// words, the fill and the line from names a bare <c>.btn</c> never sets or sets see-through. So the browser drops
/// the fill, hides the line and writes the words in the colour the button inherits. Each press says its own again
/// in those states, where it outweighs Bootstrap's rule.
/// </summary>
/// <remarks>Plain string checks on the sheet, its spaces and line ends folded to one space (ADR 0057).</remarks>
public class APressKeepsItsLookOnFocusTests
{
    /// <summary>The surface tool's presses, folded.</summary>
    private static string Presses() =>
        FoldedSheet.Read("src/web/LouisAgent.Web/Styles/web/tools/surface/_presses.scss");

    /// <summary>The main button says its words and its fill at rest again with the keyboard on it.</summary>
    [Test]
    public void WithTheKeyboardOnIt_TheMainButtonKeepsItsWordsAndFill() =>
        Assert.That(Presses(), Does.Contain(
            "&:focus-visible { color: var(--web-press-ink); "
            + "@include drawn(press-rest, var(--web-press-fill)); }"));

    /// <summary>The main button says its words again while it is pressed.</summary>
    [Test]
    public void WhileItIsPressed_TheMainButtonKeepsItsWords() =>
        Assert.That(Presses(), Does.Contain(
            "&:active:not(:disabled) { color: var(--web-press-ink); transform: $pressed; "
            + "@include drawn(press-pressed, var(--web-press-fill)); }"));

    /// <summary>The second button says its line and its words again with the keyboard on it.</summary>
    [Test]
    public void WithTheKeyboardOnIt_TheSecondButtonKeepsItsLineAndWords() =>
        Assert.That(Presses(), Does.Contain(
            "&:focus-visible { border: var(--web-press-edge); color: var(--bs-body-color); }"));

    /// <summary>
    /// A chip is drawn as the second button with its own line, and keeps that line with the keyboard on it.
    /// </summary>
    [Test]
    public void WithTheKeyboardOnIt_AChipKeepsItsOwnLine() =>
        Assert.That(Presses(), Does.Contain("&:focus-visible { border: var(--web-chip-edge); }"));
}
