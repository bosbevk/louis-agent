namespace LouisAgent.Web.Tests.Rules.Styles.Surfaces.Panes;

/// <summary>
/// A card sets its own text (F185.1 step 4, Louis's picks "A, lit windows" and then "A, names only", 2026-11-29): the
/// card's tool sets the page's text and line names again inside the card, from names a theme gives a card, so a theme
/// whose card is lit, such as After hours, gives every piece inside it dark words without the piece knowing. Among
/// them are the colours a status writes its words in, what is done, what is in place and what is still open, since a
/// status badge on a lit card wrote them pale (Louis's pick "A, a card sets its grounds too"). It sets no colour of its
/// own, since that broke the demos' mocked sites. The framework, glass, flat and retro give each card name the page's
/// own, so no page looks different.
/// </summary>
/// <remarks>
/// The pattern is the one Bootstrap's colour modes use: an element sets the colour names again, and everything inside
/// it reads them. Plain string checks on the sheets, their spaces and line ends folded to one space (ADR 0057).
/// </remarks>
public class ACardSetsItsOwnTextTests
{
    /// <summary>
    /// Each text or line name a piece inside a card reads, beside the name a theme sets it under for a card.
    /// </summary>
    private static readonly IReadOnlyDictionary<string, string> CardNameFor = new Dictionary<string, string>
    {
        ["--bs-emphasis-color"] = "--web-pane-ink",
        ["--web-bright"] = "--web-pane-bright",
        ["--bs-body-color"] = "--web-pane-text",
        ["--web-soft-text"] = "--web-pane-soft-text",
        ["--bs-secondary-color"] = "--web-pane-quiet-text",
        ["--bs-tertiary-color"] = "--web-pane-faint-text",
        ["--bs-link-color"] = "--web-pane-link",
        ["--bs-border-color"] = "--web-pane-line",
        ["--bs-success-text-emphasis"] = "--web-pane-done-text",
        ["--web-ok"] = "--web-pane-ok",
        ["--bs-warning"] = "--web-pane-warning",
        ["--web-tag-ink"] = "--web-pane-tag-ink"
    };

    /// <summary>A sheet from the repo's root, every run of spaces and line ends as one space.</summary>
    internal static string Sheet(string path) => string.Join(' ', File.ReadAllText(Path.Combine(TestPaths.RepoRoot,
            path))
        .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    /// <summary>The surface tool's panes, which draw a card.</summary>
    internal static string Panes() => Sheet("src/web/LouisAgent.Web/Styles/web/tools/surface/_panes.scss");

    /// <summary>The body of a mixin in a sheet, up to its closing brace.</summary>
    internal static string Mixin(string sheet, string opening)
    {
        int start = sheet.IndexOf(opening, StringComparison.Ordinal);
        Assert.That(start, Is.GreaterThanOrEqualTo(0), $"the sheet has {opening}");

        return sheet[start..sheet.IndexOf('}', start)];
    }

    /// <summary>
    /// The card sets every text name a piece reads again from its card name, and no colour of its own.
    /// </summary>
    [Test]
    public void TheCard_SetsEveryTextNameFromItsCardName_AndNoColourOfItsOwn()
    {
        string ownWords = Mixin(Panes(), "@mixin own-words() {");

        Assert.Multiple(() =>
        {
            foreach (var (page, card) in CardNameFor)
                Assert.That(ownWords, Does.Contain($"{page}: var({card});"));
            Assert.That(ownWords, Does.Not.Contain(" color:"), "a card's own colour broke the demos' mocked sites");
        });
    }

    /// <summary>A card always sets its words, and a float only while it wears a card's fill.</summary>
    [Test]
    public void ACard_SetsItsWords_AndAFloatOnlyOnACardsFill()
    {
        string panes = Panes();
        const string cardOpens = "$shadow: var(--web-pane-shadow), $own-words: true) {";
        const string cardSetsItsWords = $"{cardOpens} @if $own-words {{ @include own-words();";

        Assert.Multiple(() =>
        {
            Assert.That(panes, Does.Contain(cardSetsItsWords));
            Assert.That(panes, Does.Contain("$own-words: $fill == var(--web-pane-fill));"));
        });
    }

    /// <summary>With no theme, a card's words are the page's own.</summary>
    [Test]
    public void WithNoTheme_ACardsWordsAreThePagesOwn()
    {
        string surfaces = Sheet("src/web/LouisAgent.Web/Styles/web/settings/_surfaces.scss");

        Assert.Multiple(() =>
        {
            foreach (var (page, card) in CardNameFor)
                Assert.That(surfaces, Does.Contain($"{card}: var({page});"));
        });
    }

    /// <summary>
    /// The themes' mixin for a card that is the page's own, which glass, flat and retro include, gives a card the
    /// page's own words.
    /// </summary>
    [Test]
    public void TheThemesMixin_GivesACardThePagesOwnWords()
    {
        string pageOwn = Mixin(Sheet(ACardSetsItsOwnGroundsTests.ThemesCard), ACardSetsItsOwnGroundsTests.PageOwn);

        Assert.Multiple(() =>
        {
            foreach (var (page, card) in CardNameFor)
                Assert.That(pageOwn, Does.Contain($"{card}: var({page});"));
        });
    }
}
