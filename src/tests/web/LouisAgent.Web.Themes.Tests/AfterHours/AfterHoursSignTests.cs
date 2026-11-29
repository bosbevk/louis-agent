using LouisAgent.Choices;
using LouisAgent.Web.Components.Areas.Themes;
using LouisAgent.Web.Testing.Styles;
using LouisAgent.Web.Themes.AfterHours;

namespace LouisAgent.Web.Themes.Tests.AfterHours;

/// <summary>
/// F185.1: in After hours a button is a door's sign, at night and at dusk. It has the small square corner of a card's
/// row, and it hangs from two thin strings that meet above it like a sign on a nail, drawn as two slanted lines in the
/// button's own colour (Louis's pick "A, two lines as a value"). Read from what the themes project's build compiles.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0124-a-sites-look-is-a-theme-and-a-style.md">ADR 0124: a site's look is a theme and a style</seealso>
public class AfterHoursSignTests
{
    /// <summary>What stands clear before a string's line, the last half pixel of it softening in.</summary>
    private const string BeforeTheLine = "transparent calc(50% - 1.25px)";

    /// <summary>The line itself, 1.5px thick, in the button's own colour.</summary>
    private const string TheLine = "currentColor calc(50% - .75px) calc(50% + .75px)";

    /// <summary>What stands clear after the line, the first half pixel of it softening out.</summary>
    private const string AfterTheLine = "transparent calc(50% + 1.25px)";

    /// <summary>
    /// One string: a slanted line across its half of the space above the button, from the button's top edge up to the
    /// middle, softened at its edges so the slant draws smooth.
    /// </summary>
    private static string HangingString(string slant, string side) =>
        $"linear-gradient(to top {slant}, {BeforeTheLine}, {TheLine}, {AfterTheLine}) {side} / 50% 100% no-repeat";

    /// <summary>The two strings: the left one rises to the right, the right one to the left, and they meet.</summary>
    private static readonly string Strings =
        $"{HangingString("left", "left")}, {HangingString("right", "right")}";

    /// <summary>
    /// What After hours sets in one style, each value's runs of spaces and line ends folded to one space, since the
    /// sheet writes the strings over several lines.
    /// </summary>
    private static IReadOnlyDictionary<string, string> Values(SiteStyle style) =>
        ThemeSheet.Values(CompiledThemes.Css(), AfterHoursTheme.Theme, style)
            .ToDictionary(value => value.Key, value => string.Join(' ',
                value.Value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)));

    /// <summary>A button's corner is the small square one, the corner of a menu's row, at 6px.</summary>
    [TestCase(SiteStyle.Dark)]
    [TestCase(SiteStyle.Light)]
    public void AButtonsCorner_IsTheSmallOne(SiteStyle style) => Assert.Multiple(() =>
    {
        var values = Values(style);
        Assert.That(values["--web-press-radius"], Is.EqualTo("var(--web-small-radius)"));
        Assert.That(values["--web-small-radius"], Is.EqualTo("6px"));
    });

    /// <summary>
    /// At night the second button's outline is the colour of its words (Louis's pick "A, the colour of its words"), so
    /// it is pale on the page and dark on a lit card, and one colour with its strings.
    /// </summary>
    [Test]
    public void AtNight_TheSecondButtonsOutline_IsTheColourOfItsWords() =>
        Assert.That(Values(SiteStyle.Dark)["--web-press-edge"], Is.EqualTo("1.5px solid currentColor"));

    /// <summary>A button hangs from two strings in its own colour, the same in both styles.</summary>
    [TestCase(SiteStyle.Dark)]
    [TestCase(SiteStyle.Light)]
    public void AButton_HangsFromTwoStrings(SiteStyle style) =>
        Assert.That(Values(style)["--web-press-hang"], Is.EqualTo(Strings));
}
