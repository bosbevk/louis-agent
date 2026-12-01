using LouisAgent.Testing;
using LouisAgent.Web.Controls.Loading;

namespace LouisAgent.Web.Tests.Controls.Loading;

/// <summary>
/// How the loader looks: its outline in the brand's colour that every theme sets, with no colour of its own, and its
/// windows lighting up in turn only for a visitor who hasn't turned motion down, all of them still again before five
/// seconds have passed, so nothing needs a way to pause it.
/// </summary>
public class LoaderStylesTests
{
    /// <summary>The loader's own sheet, beside it in the framework's web.</summary>
    private static readonly string Sheet =
        Path.Combine(TestPaths.RepoRoot, "src/web/LouisAgent.Web/Controls/Loading/Loader.razor.scss");

    /// <summary>The line that opens the block the motion lives in.</summary>
    private const string MotionAllowed = "@media (prefers-reduced-motion: no-preference) {";

    /// <summary>WCAG 2.2.2: motion that runs longer than this needs a way to pause it.</summary>
    private const double FiveSeconds = 5.0;

    /// <summary>The sheet's lines, comments included.</summary>
    private static string[] Lines() => File.ReadAllLines(Sheet);

    /// <summary>
    /// The outline's line and both its fills read the theme's violet, so it follows every theme. That no sheet writes a
    /// colour of its own, and that every surface is drawn by the shared tools, the framework's style rules hold.
    /// </summary>
    [Test]
    public void TheOutline_ReadsTheThemesViolet()
    {
        string rules = string.Join('\n', Lines());

        Assert.Multiple(() =>
        {
            Assert.That(rules, Does.Contain("surface.lined(var(--bs-primary)"));
            Assert.That(rules.Split("surface.tint(var(--bs-primary-rgb)").Length - 1, Is.EqualTo(2));
        });
    }

    /// <summary>Nothing moves until the motion's own block, which asks that the visitor allows motion.</summary>
    [Test]
    public void ItMoves_OnlyWhereMotionIsAllowed()
    {
        string[] lines = Lines();
        int motionStarts = Array.IndexOf(lines, MotionAllowed);

        Assert.Multiple(() =>
        {
            Assert.That(motionStarts, Is.GreaterThan(0), "No block that asks whether motion is allowed.");
            Assert.That(lines.Take(motionStarts).Where(line => line.Contains("animation")), Is.Empty);
        });
    }

    /// <summary>
    /// The light rises and falls a set number of times, and the last piece of the longest column starts last, so the
    /// whole outline is still again before five seconds.
    /// </summary>
    [Test]
    public void TheLight_StopsBeforeFiveSeconds()
    {
        using var ctx = new BunitContext();
        int longestColumn = ctx.Render<Loader>(parameters => parameters
                .Add(loader => loader.Words, "Waiting.")
                .Add(loader => loader.Shape, LoaderShape.Lines))
            .Find(".loader-outline > div").Children.Length;

        double lastStart = (longestColumn - 1) * Seconds("$light-stagger");
        double runs = Seconds("$light-time") * Count("$light-count");

        Assert.That(lastStart + runs, Is.LessThan(FiveSeconds));
    }

    /// <summary>A Sass setting in seconds, read from its line, as <c>$light-time: 1.6s;</c>.</summary>
    private static double Seconds(string name) => double.Parse(ValueOf(name).TrimEnd('s'),
        System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>A Sass setting that counts, read from its line, as <c>$light-count: 2;</c>.</summary>
    private static int Count(string name) => int.Parse(ValueOf(name),
        System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>What a Sass setting's line gives it, between its colon and its semicolon.</summary>
    private static string ValueOf(string name)
    {
        string line = Lines().Single(line => line.StartsWith($"{name}:", StringComparison.Ordinal));
        return line[(name.Length + 1)..].TrimEnd(';').Trim();
    }
}
