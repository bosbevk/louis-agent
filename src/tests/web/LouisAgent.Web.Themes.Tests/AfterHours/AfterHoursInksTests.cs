using System.Globalization;
using LouisAgent.Choices;
using LouisAgent.Web.Components.Areas.Themes;
using LouisAgent.Web.Testing.Styles;
using LouisAgent.Web.Testing.Styles.Sheets;
using LouisAgent.Web.Themes.AfterHours;

namespace LouisAgent.Web.Themes.Tests.AfterHours;

/// <summary>
/// F185.1: every word After hours writes reads on what it stands on, at night and at dusk, at the 4.5 to 1 the web's
/// guidelines ask of words, worked out and never rounded up. The words on the page and on what lies on the page, the
/// dark words inside a card that is a lit window, on the card and on each small ground a piece inside it draws, a
/// tile's status over its wash on a card, a step's number and a code word wherever they stand, a button's words on its
/// fill, and the picked row of a menu over its tint of the brand's colour.
/// </summary>
/// <remarks>
/// A card sets the page's text and ground names again inside itself from the theme's names for a card (the panes'
/// own-words and own-grounds), so a value that reads a page name, such as a code word's <c>var(--bs-body-color)</c>,
/// is followed to the card's name when the pair stands in a card. The list of those names is <c>CardNames</c>, the
/// one the tests of the panes' mixins ask too.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0123-ask-the-type.md">ADR 0123: ask the type</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0124-a-sites-look-is-a-theme-and-a-style.md">ADR 0124: a site's look is a theme and a style</seealso>
public class AfterHoursInksTests
{
    /// <summary>
    /// Every word the page writes in: the strongest, the plain, the soft, the quiet, the faint, a link, the settings'
    /// words and an error's.
    /// </summary>
    private static readonly string[] PageInks =
    [
        "--bs-emphasis-color", "--web-bright", "--bs-body-color", "--web-soft-text", "--bs-secondary-color",
        "--bs-tertiary-color", "--bs-link-color", "--web-settings-text", "--web-error-text"
    ];

    /// <summary>
    /// What those words stand on outside a card: the page, a panel and the menu, the search window, what is set into
    /// the page, the bar, a chip, a veil, a frosted float such as the agent's answer, and a code listing.
    /// </summary>
    private static readonly string[] PageGrounds =
    [
        "--bs-body-bg", "--bs-secondary-bg", "--bs-tertiary-bg", "--web-menu-bg", "--web-dialog-bg",
        "--web-inset-fill", "--web-bar-fill", "--web-chip-fill", "--web-veil-fill", "--web-frost-fill", Code
    ];

    /// <summary>
    /// The words a card writes in, each the theme's name for a card, what is done and a plain tag's among them.
    /// </summary>
    private static readonly string[] CardInks =
    [
        "--web-pane-ink", "--web-pane-bright", "--web-pane-text", "--web-pane-soft-text", "--web-pane-quiet-text",
        "--web-pane-faint-text", "--web-pane-link", "--web-pane-done-text", "--web-pane-tag-ink", "--web-pane-words"
    ];

    /// <summary>
    /// How much of a panel's ground a showroom cue whose turn has come lays over what is behind it, as
    /// <c>glow.lit()</c> writes it.
    /// </summary>
    private const double LitGround = .8;

    /// <summary>The fill of a card.</summary>
    private const string Card = "--web-pane-fill";

    /// <summary>
    /// What a piece inside a card draws its own small ground from, each a page name the card sets again: the page, a
    /// panel, the menu and what is set into the page, such as a chat's bubble, a room, a well and a field.
    /// </summary>
    private static readonly string[] CardGrounds =
        ["--bs-body-bg", "--bs-secondary-bg", "--bs-tertiary-bg", "--web-inset-fill"];

    /// <summary>The colours a tile's status writes its words in: what is in place, and what is still open.</summary>
    private static readonly string[] StatusInks = ["--web-ok", "--bs-warning"];

    /// <summary>
    /// How strongly a tile's status is washed with its own colour, as its rule in <c>Tile.razor.scss</c> writes it.
    /// </summary>
    private const double StatusWash = .16;

    /// <summary>The page's own ground.</summary>
    private const string Page = "--bs-body-bg";

    /// <summary>
    /// A word on a piece that carries its own ink and fill, wherever it stands: a step's number, a code word, a
    /// shop window's sign, the main button at rest and under the pointer, the second button under the pointer, and
    /// your message.
    /// </summary>
    private static readonly (string Ink, string Ground)[] PieceInks =
    [
        ("--web-step-ink", "--web-step-fill"),
        ("--web-code-word-ink", "--web-code-word-fill"),
        ("--web-sign-ink", "--web-sign-fill"),
        ("--web-press-ink", "--web-press-fill"),
        ("--web-press-ink", "--web-press-hover-fill"),
        ("--web-quiet-hover-ink", "--web-quiet-hover-fill"),
        ("--web-on-primary", "--bs-success")
    ];

    /// <summary>The words of a code listing, on the code's ground.</summary>
    private static readonly string[] CodeInks = ["--web-code-number", "--web-code-comment"];

    /// <summary>The ground a code listing stands on.</summary>
    private const string Code = "--web-code-bg";

    /// <summary>The brand's colour, which tints a picked row.</summary>
    private const string Brand = "--bs-primary";

    /// <summary>
    /// How strongly a page menu's open page is tinted, as its rule in <c>PageMenu.razor.scss</c> writes it.
    /// </summary>
    private const double PageMenuTint = .16;

    /// <summary>
    /// How strongly a dropdown's picked row is tinted, as its rule in <c>web/chat/_bars.scss</c> writes it.
    /// </summary>
    private const double DropdownTint = .14;

    /// <summary>Both of After hours' styles: night, and dusk.</summary>
    private static readonly SiteStyle[] Styles = [SiteStyle.Dark, SiteStyle.Light];

    /// <summary>Every word on what it stands on outside a card, in each style.</summary>
    private static IEnumerable<TestCaseData> OnThePage() =>
        from style in Styles
        from ink in PageInks
        from ground in PageGrounds
        select new TestCaseData(style, ink, ground).SetArgDisplayNames(style.Wire(), ink, ground);

    /// <summary>Every word a card writes on its fill, in each style.</summary>
    private static IEnumerable<TestCaseData> InACard() =>
        from style in Styles
        from ink in CardInks
        select new TestCaseData(style, ink).SetArgDisplayNames(style.Wire(), ink);

    /// <summary>Every word a card writes on each ground a piece inside it draws, in each style.</summary>
    private static IEnumerable<TestCaseData> OnAGroundInACard() =>
        from style in Styles
        from ink in CardInks
        from ground in CardGrounds
        select new TestCaseData(style, ink, ground).SetArgDisplayNames(style.Wire(), ink, ground);

    /// <summary>The two glass colours a card may be given, and a share written as a percentage's whole.</summary>
    private static readonly string[] Tints = ["--web-glass-white", "--web-glass-grey"];

    private const double WholeShare = 100;

    /// <summary>Every word a card writes on each glass colour it may be given, in each style.</summary>
    private static IEnumerable<TestCaseData> OnATint() =>
        from style in Styles
        from ink in CardInks
        from tint in Tints
        select new TestCaseData(style, ink, tint).SetArgDisplayNames(style.Wire(), ink, tint);

    /// <summary>Each status's word over its wash on a card, in each style.</summary>
    private static IEnumerable<TestCaseData> AStatusInACard() =>
        from style in Styles
        from ink in StatusInks
        select new TestCaseData(style, ink).SetArgDisplayNames(style.Wire(), ink);

    /// <summary>Each piece's word on its fill, on the page and inside a card, in each style.</summary>
    private static IEnumerable<TestCaseData> OnAPiece() =>
        from style in Styles
        from piece in PieceInks
        from inACard in new[] { false, true }
        select new TestCaseData(style, piece.Ink, piece.Ground, inACard)
            .SetArgDisplayNames(style.Wire(), piece.Ink, piece.Ground, inACard ? "in a card" : "on the page");

    /// <summary>Each of a listing's words, in each style.</summary>
    private static IEnumerable<TestCaseData> InAListing() =>
        from style in Styles
        from ink in CodeInks
        select new TestCaseData(style, ink).SetArgDisplayNames(style.Wire(), ink);

    /// <summary>The values After hours sets in one style.</summary>
    private static IReadOnlyDictionary<string, string> Values(SiteStyle style) =>
        ThemeSheet.Values(CompiledThemes.Css(), AfterHoursTheme.Theme, style);

    /// <summary>
    /// The colour a name comes to in one style, followed through each <c>var()</c> it reads, and inside a card
    /// through the card's own name for a page name. Refused with its name when the style leaves it unset or it is no
    /// colour.
    /// </summary>
    private static string Colour(IReadOnlyDictionary<string, string> values, string name, bool inACard)
    {
        string value = Value(values, name, inACard);

        Assert.That(value, Does.StartWith("#"), $"{name} comes to a colour");
        return value;
    }

    /// <summary>
    /// What a name comes to in one style, followed through each <c>var()</c> it reads, and inside a card through the
    /// card's own name for a page name.
    /// </summary>
    private static string Value(IReadOnlyDictionary<string, string> values, string name, bool inACard)
    {
        string looked = inACard && CardNames.All.TryGetValue(name, out var cardName) ? cardName : name;
        string value = values.GetValueOrDefault(looked, "");
        const string read = "var(";

        // A card's own name that reads a page name, such as a card whose words are the page's own, means the page's
        // value, so it is followed outside the card from there.
        bool stillInACard = inACard && looked == name;
        return value.StartsWith(read, StringComparison.Ordinal)
            ? Value(values, value[read.Length..^1], stillInACard)
            : value;
    }

    /// <summary>A word reads on its ground, said with both colours when it does not.</summary>
    private static void Reads(IReadOnlyDictionary<string, string> values, string ink, string ground, bool inACard)
    {
        string words = Colour(values, ink, inACard);
        string fill = Colour(values, ground, inACard);

        Assert.That(Contrast.Between(words, fill), Is.GreaterThanOrEqualTo(Contrast.ForWords),
            $"{ink} {words} on {ground} {fill}");
    }

    /// <summary>A word of the page reads on everything that lies on the page outside a card.</summary>
    [TestCaseSource(nameof(OnThePage))]
    public void AWordOfThePage_ReadsOnWhatItStandsOn(SiteStyle style, string ink, string ground) =>
        Reads(Values(style), ink, ground, inACard: false);

    /// <summary>A card's word reads on the card's fill.</summary>
    [TestCaseSource(nameof(InACard))]
    public void ACardsWord_ReadsOnTheCard(SiteStyle style, string ink) =>
        Reads(Values(style), ink, Card, inACard: true);

    /// <summary>
    /// A card's word reads on each small ground a piece inside the card draws from the page's ground names, which the
    /// card sets again (Louis's pick "A, a card sets its grounds too").
    /// </summary>
    [TestCaseSource(nameof(OnAGroundInACard))]
    public void ACardsWord_ReadsOnEachGroundInIt(SiteStyle style, string ink, string ground) =>
        Reads(Values(style), ink, ground, inACard: true);

    /// <summary>
    /// A tile's status on a card, in place or still open, reads in its own colour over the wash of that colour the
    /// tile lays on the card.
    /// </summary>
    [TestCaseSource(nameof(AStatusInACard))]
    public void AStatusWord_ReadsOverItsWashOnACard(SiteStyle style, string ink)
    {
        var values = Values(style);
        string words = Colour(values, ink, inACard: true);
        string wash = Contrast.Blend(words, StatusWash, Colour(values, Card, inACard: true));

        Assert.That(Contrast.Between(words, wash), Is.GreaterThanOrEqualTo(Contrast.ForWords),
            $"{ink} {words} over its wash {wash}");
    }

    /// <summary>
    /// A showroom cue whose turn has come is a card that lays a panel's ground see-through over the rail behind it,
    /// read from the ground's number form, under the card's strongest words. So the number form a card sets again
    /// must be the card's own ground, not the page's.
    /// </summary>
    [TestCaseSource(nameof(Styles))]
    public void ALitCuesWords_ReadOnItsSeeThroughGround(SiteStyle style)
    {
        var values = Values(style);
        string words = Colour(values, "--bs-emphasis-color", inACard: true);
        string panel = Contrast.FromNumbers(Value(values, "--bs-secondary-bg-rgb", inACard: true));
        string ground = Contrast.Blend(panel, LitGround, Colour(values, "--web-veil-fill", inACard: false));

        Assert.That(Contrast.Between(words, ground), Is.GreaterThanOrEqualTo(Contrast.ForWords),
            $"a lit cue's {words} on {ground}");
    }

    /// <summary>
    /// A card given a white or grey glass shows at least the theme's least of it over the page, however little the
    /// card asks for (Louis's pick "Tint from the lit card"). So every word the card writes reads on that least.
    /// </summary>
    [TestCaseSource(nameof(OnATint))]
    public void ACardsWord_ReadsOnItsTintAtTheLeast(SiteStyle style, string ink, string tint)
    {
        var values = Values(style);
        string least = Value(values, "--web-glass-least", inACard: false);
        double share = double.Parse(least.TrimEnd('%'), CultureInfo.InvariantCulture) / WholeShare;
        string ground = Contrast.Blend(Colour(values, tint, inACard: false), share, Colour(values, Page, false));
        string words = Colour(values, ink, inACard: true);

        Assert.That(Contrast.Between(words, ground), Is.GreaterThanOrEqualTo(Contrast.ForWords),
            $"{ink} {words} on {tint} at {least}, {ground}");
    }

    /// <summary>A piece's word reads on its own fill, on the page and inside a card.</summary>
    [TestCaseSource(nameof(OnAPiece))]
    public void APiecesWord_ReadsOnItsFill(SiteStyle style, string ink, string ground, bool inACard) =>
        Reads(Values(style), ink, ground, inACard);

    /// <summary>A code listing's numbers and comments read on the code's ground.</summary>
    [TestCaseSource(nameof(InAListing))]
    public void AListingsWord_ReadsOnTheCode(SiteStyle style, string ink) =>
        Reads(Values(style), ink, Code, inACard: false);

    /// <summary>The topic line's purple reads on the page.</summary>
    [TestCaseSource(nameof(Styles))]
    public void ThePurple_ReadsOnThePage(SiteStyle style) =>
        Reads(Values(style), "--web-purple", Page, inACard: false);

    /// <summary>
    /// The five accents a tile, a status or a demo may write a word in, such as the line over a demo's title.
    /// </summary>
    private static readonly string[] Accents =
        ["--bs-danger", "--bs-warning", "--bs-info", "--web-ok", "--web-purple"];

    /// <summary>
    /// Every word of the page, and a word in each accent, in each style: what can stand on the bare sky.
    /// </summary>
    private static IEnumerable<TestCaseData> OnTheSky() =>
        from style in Styles
        from ink in PageInks.Concat(Accents)
        select new TestCaseData(style, ink).SetArgDisplayNames(style.Wire(), ink);

    /// <summary>
    /// The colours the sky runs through from its top to its foot in one style, read from the picture the themes
    /// project serves: each <c>stop-color</c> of its first gradient, which is the sky itself.
    /// </summary>
    private static IReadOnlyList<string> SkyColours(SiteStyle style)
    {
        const string stop = "stop-color=\"";
        string sky = File.ReadAllText(Path.Combine(
            TestPaths.RepoRoot, "src/web/LouisAgent.Web.Themes/wwwroot/after-hours", style.Wire(), "sky.svg"));
        string gradient = sky[..sky.IndexOf("</linearGradient>", StringComparison.Ordinal)];

        return [.. gradient.Split(stop).Skip(1).Select(rest => rest[..rest.IndexOf('"')])];
    }

    /// <summary>
    /// A word of the page reads on the sky behind it (Louis's pick "B, the mockup's sky"), from the sky's top to its
    /// foot, since the sky stays still and a word may stand anywhere on it.
    /// </summary>
    [TestCaseSource(nameof(OnTheSky))]
    public void AWordOfThePage_ReadsOnTheSky(SiteStyle style, string ink)
    {
        string words = Colour(Values(style), ink, inACard: false);

        Assert.Multiple(() =>
        {
            foreach (string sky in SkyColours(style))
                Assert.That(Contrast.Between(words, sky), Is.GreaterThanOrEqualTo(Contrast.ForWords),
                    $"{ink} {words} on the sky's {sky}");
        });
    }

    /// <summary>
    /// A page menu's open page reads in the brand's deep words over the brand's tint on the page, and a dropdown's
    /// picked row in the strongest words over its tint on the menu.
    /// </summary>
    [TestCaseSource(nameof(Styles))]
    public void ThePickedRowOfAMenu_ReadsOverItsTint(SiteStyle style)
    {
        var values = Values(style);
        string brand = Colour(values, Brand, inACard: false);
        string openPage = Contrast.Blend(brand, PageMenuTint, Colour(values, Page, inACard: false));
        string pickedRow = Contrast.Blend(brand, DropdownTint, Colour(values, "--web-menu-bg", inACard: false));
        string openPageWords = Colour(values, "--bs-primary-text-emphasis", inACard: false);
        string pickedRowWords = Colour(values, "--bs-emphasis-color", inACard: false);

        Assert.Multiple(() =>
        {
            Assert.That(Contrast.Between(openPageWords, openPage), Is.GreaterThanOrEqualTo(Contrast.ForWords),
                $"the open page {openPageWords} on {openPage}");
            Assert.That(Contrast.Between(pickedRowWords, pickedRow), Is.GreaterThanOrEqualTo(Contrast.ForWords),
                $"the picked row {pickedRowWords} on {pickedRow}");
        });
    }
}
