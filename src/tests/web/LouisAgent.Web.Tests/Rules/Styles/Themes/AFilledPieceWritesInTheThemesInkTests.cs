using LouisAgent.Web.Testing.Styles.Sheets;

namespace LouisAgent.Web.Tests.Rules.Styles.Themes;

/// <summary>
/// A piece filled with an accent writes its words in the colour the theme names for them. An accent is deep in a
/// light style and light in a dark one, so white words that read on it by day are lost on it at night. The
/// framework lists <c>--web-on-accent</c> among its colours, a theme sets it beside each style's accents, and every
/// piece the glow tool fills reads it.
/// </summary>
/// <remarks>Plain string checks on the sheets, read as text (ADR 0057).</remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0124-a-sites-look-is-a-theme-and-a-style.md">ADR 0124: a site's look is a theme and a style</seealso>
public class AFilledPieceWritesInTheThemesInkTests
{
    /// <summary>The framework's web, from the repo's root.</summary>
    private const string Web = "src/web/LouisAgent.Web";

    /// <summary>The folders of the framework's web that hold its sheets: a control's own, and the shared.</summary>
    private static readonly string[] SheetFolders = ["Controls", "Styles"];

    /// <summary>The two ways the glow tool fills a piece with a colour: run into its lighter shade, and a dot.</summary>
    private static readonly string[] Fills = ["glow.fill(", "glow.dot("];

    /// <summary>What starts the line that says a rule's words' colour.</summary>
    private const string WordsColour = "color:";

    /// <summary>The words' colour a filled piece writes: the theme's name for the words on an accent.</summary>
    private const string ThemesInk = "color: var(--web-on-accent)";

    /// <summary>
    /// Every rule that fills its piece with the glow tool and says a colour for its words says the theme's, such as
    /// the showroom's pill, a demo's play button, the chip of the demo on screen, an offer's bar, a lit cue's
    /// number and a note's mark.
    /// </summary>
    [Test]
    public void APieceFilledWithAnAccent_WritesItsWordsInTheThemesInk()
    {
        var inAnotherInk = SheetFolders
            .SelectMany(folder => Directory.EnumerateFiles(
                Path.Combine(TestPaths.RepoRoot, Web, folder), "*.scss", SearchOption.AllDirectories))
            .SelectMany(InAnotherInk);

        Assert.That(inAnotherInk, Is.Empty);
    }

    /// <summary>
    /// The rules of one sheet that fill their piece and write its words in a colour other than the theme's, each
    /// with its sheet's name.
    /// </summary>
    private static IEnumerable<string> InAnotherInk(string file) =>
        Rules(File.ReadAllText(file))
            .Where(rule => Fills.Any(fill => rule.Contains(fill, StringComparison.Ordinal)))
            .Where(rule => Lines(rule).Any(line =>
                line.StartsWith(WordsColour, StringComparison.Ordinal) && line != ThemesInk))
            .Select(rule => $"{Path.GetFileName(file)}: {rule.Trim()}");

    /// <summary>
    /// The icon on the chip of the demo on screen stands on the same fill, so it is drawn in the same ink.
    /// </summary>
    [Test]
    public void TheIconOnTheChipOnScreen_IsDrawnInTheThemesInk() =>
        Assert.That(FoldedSheet.Read($"{Web}/Controls/Site/Showroom/Shell/DemoChips.razor.scss"),
            Does.Contain(".demo-chip.is-current .chip-icon { color: var(--web-on-accent); }"));

    /// <summary>
    /// The button on an offer's bar is filled with the bar's own words' colour, so it stands out on the bar in each
    /// style as the words do.
    /// </summary>
    [Test]
    public void TheButtonOnAnAccentsBar_IsFilledWithTheBarsWordsColour() =>
        Assert.That(FoldedSheet.Read($"{Web}/Styles/web/tools/_glow.scss"),
            Does.Contain("@mixin counter() { background: var(--web-on-accent);"));

    /// <summary>
    /// The framework lists the name among its colours, so every theme must set it in each of its styles.
    /// </summary>
    [Test]
    public void TheFramework_ListsTheNameAmongItsColours() =>
        Assert.That(FoldedSheet.Read($"{Web}/Styles/web/settings/_colours.scss"),
            Does.Contain("--web-on-accent: #"));

    /// <summary>
    /// What each rule of a sheet holds: the text from a rule's opening brace up to the next closing one, so a rule
    /// with a rule nested in it comes with that one's lines too.
    /// </summary>
    private static IEnumerable<string> Rules(string sheet) =>
        sheet.Split('}')
            .Where(part => part.Contains('{'))
            .Select(part => part[(part.IndexOf('{') + 1)..]);

    /// <summary>The lines of a rule, each without the space around it.</summary>
    private static IEnumerable<string> Lines(string rule) => rule.Split(';').Select(line => line.Trim());
}
