namespace LouisAgent.Web.Tests.Rules.Styles.Surfaces.Panes;

/// <summary>
/// A card sets its own grounds (F185.1, Louis's pick "A, a card sets its grounds too", 2026-11-29): a piece inside a
/// card that draws a small ground of its own, such as a status pill, a well, a field or a chat's bubble, reads it from
/// the page's ground names. On a lit card those stayed the page's dark ones under the card's dark words. So the card's
/// tool sets the page's ground names again inside the card, from names a theme gives a card, as it does its words,
/// and draws no ground of its own. The framework, glass, flat and retro give each card name the page's own, so no
/// page looks different.
/// </summary>
/// <remarks>
/// The pattern is the one Bootstrap's colour modes use, as for a card's words: an element sets the names again, and
/// everything inside it reads them. Plain string checks on the sheets, their spaces and line ends folded to one space
/// (ADR 0057).
/// </remarks>
public class ACardSetsItsOwnGroundsTests
{
    /// <summary>The themes' sheet that holds the values of a card that is the page's own.</summary>
    internal const string ThemesCard = "src/web/LouisAgent.Web.Themes/Styles/_theme-card.scss";

    /// <summary>The opening of that sheet's mixin, which glass, flat and retro include.</summary>
    internal const string PageOwn = "@mixin page-own() {";

    /// <summary>
    /// Each ground name a piece inside a card reads, beside the name a theme sets it under for a card: the page, a
    /// panel, the menu and what is set into the page.
    /// </summary>
    private static readonly IReadOnlyDictionary<string, string> CardGroundFor = new Dictionary<string, string>
    {
        ["--bs-body-bg"] = "--web-pane-page-fill",
        ["--bs-secondary-bg"] = "--web-pane-panel-fill",
        ["--bs-tertiary-bg"] = "--web-pane-menu-fill",
        ["--web-inset-fill"] = "--web-pane-inset-fill"
    };

    /// <summary>
    /// The card sets every ground name a piece reads again from its card name, and no ground of its own.
    /// </summary>
    [Test]
    public void TheCard_SetsEveryGroundNameFromItsCardName_AndNoGroundOfItsOwn()
    {
        string ownGrounds = ACardSetsItsOwnTextTests.Mixin(ACardSetsItsOwnTextTests.Panes(), "@mixin own-grounds() {");

        Assert.Multiple(() =>
        {
            foreach (var (page, card) in CardGroundFor)
                Assert.That(ownGrounds, Does.Contain($"{page}: var({card});"));
            Assert.That(ownGrounds, Does.Not.Contain("background"), "the card's fill is the pane's to draw");
        });
    }

    /// <summary>
    /// A card sets its grounds where it sets its words, so a float does so only while it wears a card's fill.
    /// </summary>
    [Test]
    public void ACard_SetsItsGrounds_WhereItSetsItsWords() =>
        Assert.That(ACardSetsItsOwnTextTests.Panes(),
            Does.Contain("@if $own-words { @include own-words(); @include own-grounds(); }"));

    /// <summary>With no theme, a card's grounds are the page's own.</summary>
    [Test]
    public void WithNoTheme_ACardsGroundsAreThePagesOwn()
    {
        string surfaces = ACardSetsItsOwnTextTests.Sheet("src/web/LouisAgent.Web/Styles/web/settings/_surfaces.scss");

        Assert.Multiple(() =>
        {
            foreach (var (page, card) in CardGroundFor)
                Assert.That(surfaces, Does.Contain($"{card}: var({page});"));
        });
    }

    /// <summary>The themes' mixin for a card that is the page's own gives a card the page's own grounds.</summary>
    [Test]
    public void TheThemesMixin_GivesACardThePagesOwnGrounds()
    {
        string pageOwn = ACardSetsItsOwnTextTests.Mixin(ACardSetsItsOwnTextTests.Sheet(ThemesCard), PageOwn);

        Assert.Multiple(() =>
        {
            foreach (var (page, card) in CardGroundFor)
                Assert.That(pageOwn, Does.Contain($"{card}: var({page});"));
        });
    }

    /// <summary>
    /// Glass, flat and retro give a card the page's own words and grounds, through the themes' mixin.
    /// </summary>
    [TestCase("src/web/LouisAgent.Web.Themes/Styles/theme-glass/_light.scss")]
    [TestCase("src/web/LouisAgent.Web.Themes/Styles/theme-glass/_dark.scss")]
    [TestCase("src/web/LouisAgent.Web.Themes/Styles/theme-flat/_light.scss")]
    [TestCase("src/web/LouisAgent.Web.Themes/Styles/theme-flat/_dark.scss")]
    [TestCase("demos/louis-agent/web/LouisAgent.CodeReview/Styles/retro/_light.scss")]
    [TestCase("demos/louis-agent/web/LouisAgent.CodeReview/Styles/retro/_dark.scss")]
    public void EachTheme_GivesACardThePagesOwn(string sheet) =>
        Assert.That(ACardSetsItsOwnTextTests.Sheet(sheet), Does.Contain("@include theme-card.page-own();"));
}
