using System.Text.RegularExpressions;

namespace LouisAgent.CodeReview.Tests.Styles;

/// <summary>
/// The sidebar's settings line up on every site (FX65, Louis on the coding agent's app: "margins not right"): the
/// animations checkbox had its rule only in Puls's stylesheet, so on any other site it sat flush against the edge, out
/// of line with the boxes above it, and the theme picker's list painted the page's near-white text on the browser's
/// white, so "Retro terminal" could not be read. The framework's toggle carries its own rule now, and a list's options
/// sit on the menu's colour.
/// </summary>
public class SettingsStyleTests
{
    /// <summary>The CSS the build makes for this site, the framework's components' bundle included.</summary>
    private static string Css => SassStylesheet.Of("LouisAgent.CodeReview").Read();

    /// <summary>The declarations of the first rule for this selector, or a failure naming it.</summary>
    private static string RuleOf(string selector)
    {
        var match = Regex.Match(Css, Regex.Escape(selector) + @"\s*\{([^}]*)\}");
        Assert.That(match.Success, Is.True, $"no rule for {selector}");
        return match.Groups[1].Value;
    }

    /// <summary>
    /// Every setting is a framework field, the motion checkbox, the location box and the currency among them, and
    /// they share one rule for their side margins, so they line up; no setting keeps a look of its own.
    /// </summary>
    [Test]
    public void TheMotionCheckbox_LinesUpWithTheOtherSettings()
    {
        var fields = Regex.Match(Css, @"\.sidebar-settings(\[b-[a-z0-9]+\])? \.field\s*\{([^}]*)\}");

        Assert.Multiple(() =>
        {
            Assert.That(fields.Success, Is.True, "no rule for the settings' fields");
            Assert.That(fields.Groups[2].Value, Does.Match(@"margin:\s*10px 8px 0"), "the settings' side margins");
            Assert.That(Css, Does.Not.Match(@"(^|[\s}])\.settings\s*\{"), "a setting with a look of its own");
        });
    }

    /// <summary>A picker's arrow sits a little in from its edge (Louis: "icon must move a bit in").</summary>
    [Test]
    public void APickersArrow_SitsInFromTheEdge() =>
        Assert.That(Css, Does.Match(@"select\.field-box\s*\{\s*padding-right:\s*1[2-9]px"));

    /// <summary>
    /// A picker's open list is the menu's dark with the bright text, never bright text on the browser's white.
    /// </summary>
    [Test]
    public void APickersOptions_SitOnTheMenusColour() =>
        Assert.That(RuleOf("select.field-box option"), Does.Contain("background: var(--web-menu-bg)"));
}
