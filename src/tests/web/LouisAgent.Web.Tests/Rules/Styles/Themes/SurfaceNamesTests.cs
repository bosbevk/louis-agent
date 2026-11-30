using LouisAgent.Web.Testing.Styles;

namespace LouisAgent.Web.Tests.Rules.Styles.Themes;

/// <summary>
/// F151.1: the colour names can't say "glass", so the framework names the surfaces too: a pane, a bar, a press, the
/// mark, you and the agent, and five steps of violet. A theme sets each one, so the list is the contract, and this
/// holds the sheet to it name for name. Every site forwards the sheet straight after the colours, so its values sit
/// with the framework's and a site's own come after.
/// </summary>
public class SurfaceNamesTests
{
    /// <summary>
    /// F151.4: a drawing a theme may lay on a piece, one for each part and state (Louis's pick A of three: a drawing
    /// is a value), named for its file in the glass theme's drawings. Before the list that reads it, since static
    /// fields are filled in order.
    /// </summary>
    private static readonly string[] Art =
    [
        "field-focus", "field-rest", "focus-pane", "focus-pill", "gem", "group", "knob",
        "mark", "mark-ball", "mark-o",
        "pane-hover", "pane-picked", "pane-rest", "pane-showing",
        "press-disabled", "press-hover", "press-pressed", "press-rest",
        "quiet-press-disabled", "quiet-press-hover", "quiet-press-picked", "quiet-press-pressed", "quiet-press-rest",
        "slider-fill", "slider-track", "status", "tag-agent", "tag-you", "tag",
        "toggle-off-disabled", "toggle-off", "toggle-on-disabled", "toggle-on", "well"
    ];

    /// <summary>The names a theme sets beside the colours, as the F151 plan lists them.</summary>
    private static readonly string[] Surfaces =
    [
        "--web-pane-fill", "--web-pane-edge", "--web-pane-rim", "--web-pane-light", "--web-pane-shadow",
        "--web-pane-blur", "--web-pane-radius",
        "--web-small-radius", "--web-block-radius", "--web-window-radius", "--web-pill-radius", "--web-field-radius",
        "--web-press-radius", "--web-press-hang",
        "--web-pane-hover-lift", "--web-pane-hover-edge", "--web-pane-hover-shadow",
        "--web-lens-wall", "--web-lens-rise", "--web-lens-frost", "--web-lens-water",
        "--web-glass-white", "--web-glass-grey", "--web-glass-least", "--web-tilt",
        "--web-pane-ink", "--web-pane-bright", "--web-pane-text", "--web-pane-soft-text", "--web-pane-quiet-text",
        "--web-pane-faint-text", "--web-pane-link", "--web-pane-line",
        "--web-pane-done-text", "--web-pane-ok", "--web-pane-warning", "--web-pane-tag-ink",
        "--web-pane-words", "--web-pane-done-text-rgb", "--web-pane-ok-rgb", "--web-pane-warning-rgb",
        "--web-pane-page-fill", "--web-pane-panel-fill", "--web-pane-menu-fill", "--web-pane-inset-fill",
        "--web-pane-page-fill-rgb", "--web-pane-panel-fill-rgb", "--web-pane-menu-fill-rgb",
        "--web-float-shadow", "--web-frost-fill", "--web-frost-blur",
        "--web-veil-fill", "--web-veil-edge", "--web-veil-blur",
        "--web-inset-fill", "--web-inset-edge",
        "--web-tray-fill", "--web-tray-edge", "--web-tray-shadow", "--web-tray-blur", "--web-tray-space",
        "--web-bar-fill", "--web-bar-edge", "--web-bar-blur",
        "--web-press-fill", "--web-press-ink", "--web-press-edge", "--web-press-shadow",
        "--web-dock-fill", "--web-dock-edge", "--web-dock-blur",
        "--web-sunk-fill", "--web-sunk-shadow", "--web-sunk-lit",
        "--web-chip-fill", "--web-chip-edge", "--web-chip-blur",
        "--web-page-lines", "--web-page-lights", "--web-wordmark-o",
        "--web-press-hover-fill", "--web-quiet-hover-fill", "--web-quiet-hover-ink", "--web-chip-hover-edge",
        "--web-icon-fill", "--web-icon-shadow",
        "--web-mark-fill", "--web-mark-gloss", "--web-mark-ink",
        "--web-you", "--web-agent",
        "--web-violet-0", "--web-violet-1", "--web-violet-2", "--web-violet-3", "--web-violet-4",
        "--web-code-word-fill", "--web-code-word-ink", "--web-code-word-edge",
        "--web-step-fill", "--web-step-ink", "--web-tag-ink", "--web-step-edge", "--web-step-shadow",
        "--web-step-radius",
        "--web-step-face", "--web-working-light",
        "--web-sign-fill", "--web-sign-ink",
        .. Art.Select(drawing => $"--web-art-{drawing}"),
        "--web-plain-ring-width"
    ];

    private const string Colours = "web/settings/colours";

    private const string SurfacesSheet = "web/settings/surfaces";

    private static string Sheet => Path.Combine(TestPaths.RepoRoot,
        "src/web/LouisAgent.Web/Styles/web/settings/_surfaces.scss");

    /// <summary>The sites whose styles are written in Sass, each with its list in <c>app.scss</c>.</summary>
    private static IEnumerable<string> SassSites() =>
        FrameworkWebSites.Folders().Where(site => File.Exists(Path.Combine(site, "Styles", "app.scss")));

    /// <summary>The sheet sets exactly the surface names, no more and none fewer.</summary>
    [Test]
    public void TheSurfacesSheet_SetsEverySurfaceName_AndNoOther()
    {
        Assert.That(File.Exists(Sheet), Is.True, "the surfaces have a sheet of their own");

        Assert.That(ThemeSheet.NamesToSet(File.ReadAllText(Sheet)), Is.EqualTo(Surfaces));
    }

    /// <summary>Every site forwards the surfaces straight after the framework's colours.</summary>
    [Test]
    public void EverySite_ForwardsTheSurfaces_StraightAfterTheColours()
    {
        var sites = SassSites().ToList();
        Assert.That(sites, Has.Count.GreaterThanOrEqualTo(4), "the sites' lists were found");

        var astray = sites
            .Where(site => !SurfacesFollowColours(new SassStylesheet(site).Listed()))
            .Select(FrameworkWebSites.NameOf);

        Assert.That(astray, Is.Empty);
    }

    /// <summary>Whether a list names the surfaces on the line straight after the colours.</summary>
    private static bool SurfacesFollowColours(IReadOnlyList<string> listed)
    {
        var forwards = listed.ToList();
        return forwards.Contains(Colours) && forwards.IndexOf(SurfacesSheet) == forwards.IndexOf(Colours) + 1;
    }
}
