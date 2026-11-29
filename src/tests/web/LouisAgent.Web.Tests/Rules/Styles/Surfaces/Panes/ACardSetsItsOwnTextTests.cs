using LouisAgent.Web.Testing.Styles.Sheets;

namespace LouisAgent.Web.Tests.Rules.Styles.Surfaces.Panes;

/// <summary>
/// A card sets its own text (F185.1 step 4, Louis's picks "A, lit windows" and then "A, names only", 2026-11-29): the
/// card's tool sets the page's text and line names again inside the card, from names a theme gives a card, so a theme
/// whose card is lit, such as After hours, gives every piece inside it dark words without the piece knowing. Among
/// them are the colours a status writes its words in, what is done, what is in place and what is still open, since a
/// status badge on a lit card wrote them pale (Louis's pick "A, a card sets its grounds too"). Those three are set
/// again in their number form too, which a see-through colour reads, so both forms stay one value. It sets no colour
/// of its own, since that broke the demos' mocked sites. The framework, glass, flat and retro give each card name the
/// page's own, so no page looks different.
/// </summary>
/// <remarks>
/// The pattern is the one Bootstrap's colour modes use: an element sets the colour names again, and everything inside
/// it reads them. Plain string checks on the sheets, their spaces and line ends folded to one space (ADR 0057).
/// </remarks>
public class ACardSetsItsOwnTextTests
{
    /// <summary>The surface tool's panes, which draw a card.</summary>
    internal const string Panes = "src/web/LouisAgent.Web/Styles/web/tools/surface/_panes.scss";

    /// <summary>The framework's own values for every surface name.</summary>
    internal const string Surfaces = "src/web/LouisAgent.Web/Styles/web/settings/_surfaces.scss";

    /// <summary>Every text name a card sets again, in its plain form and its number form.</summary>
    private static IEnumerable<KeyValuePair<string, string>> Words() =>
        CardNames.ForWords.Concat(CardNames.ForWordsAsNumbers);

    /// <summary>
    /// The card sets every text name a piece reads again from its card name, in both forms where it has both, and no
    /// colour of its own.
    /// </summary>
    [Test]
    public void TheCard_SetsEveryTextNameFromItsCardName_AndNoColourOfItsOwn()
    {
        string ownWords = FoldedSheet.Mixin(FoldedSheet.Read(Panes), "@mixin own-words() {");

        Assert.Multiple(() =>
        {
            foreach (var (page, card) in Words())
                Assert.That(ownWords, Does.Contain($"{page}: var({card});"));
            Assert.That(ownWords, Does.Not.Contain(" color:"), "a card's own colour broke the demos' mocked sites");
        });
    }

    /// <summary>
    /// A word placed straight in a card, which no rule colours, takes the card's own words (Louis's pick "A, a card
    /// writes its own colour"), inside <c>:where()</c>, so a piece's own colour still wins. A colour handed down from
    /// what holds the card does not, so a holder with words of its own sets the name, as the mock tool does.
    /// </summary>
    [Test]
    public void AWordWithNoRule_TakesTheCardsOwnWords_UnderAPiecesOwnColour()
    {
        string panes = FoldedSheet.Read(Panes);
        const string ownColour = "@mixin own-colour() { @at-root :where(#{&}) { color: var(--web-pane-words); } }";

        Assert.Multiple(() =>
        {
            Assert.That(panes, Does.Contain(ownColour));
            Assert.That(panes, Does.Contain("@include own-words(); @include own-grounds(); @include own-colour(); }"));
            Assert.That(FoldedSheet.Read(Surfaces), Does.Contain("--web-pane-words: currentColor;"));
            Assert.That(FoldedSheet.Mixin(FoldedSheet.Read(ACardSetsItsOwnGroundsTests.ThemesCard),
                ACardSetsItsOwnGroundsTests.PageOwn), Does.Contain("--web-pane-words: currentColor;"));
        });
    }

    /// <summary>A card always sets its words, and a float only while it wears a card's fill.</summary>
    [Test]
    public void ACard_SetsItsWords_AndAFloatOnlyOnACardsFill()
    {
        string panes = FoldedSheet.Read(Panes);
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
        string surfaces = FoldedSheet.Read(Surfaces);

        Assert.Multiple(() =>
        {
            foreach (var (page, card) in Words())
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
        string pageOwn = FoldedSheet.Mixin(
            FoldedSheet.Read(ACardSetsItsOwnGroundsTests.ThemesCard), ACardSetsItsOwnGroundsTests.PageOwn);

        Assert.Multiple(() =>
        {
            foreach (var (page, card) in Words())
                Assert.That(pageOwn, Does.Contain($"{card}: var({page});"));
        });
    }
}
