namespace LouisAgent.Web.Tests.Rules.Styles.Surfaces.Panes;

/// <summary>
/// A piece that draws a ground of its own from a name a card sets again, and writes on it, names its words too
/// (F185.1, Louis's pick "A, a card sets its grounds too"). The design page's field and the home page's booking slip
/// had no colour of their own, so they took the page's pale words from what holds them, and on a lit card, whose
/// grounds are now light, those words would no longer read. Each writes in the body's words, which a card sets again,
/// and which is the colour each already had in glass and flat.
/// </summary>
/// <remarks>
/// Plain string checks on the pieces' own sheets, their spaces and line ends folded to one space (ADR 0057).
/// </remarks>
public class APieceOnItsOwnGroundHasWordsTests
{
    /// <summary>The body's words, as a piece's own colour.</summary>
    private const string BodysWords = "color: var(--bs-body-color);";

    /// <summary>The design page's field writes in the body's words on its ground.</summary>
    [Test]
    public void TheField_WritesInTheBodysWords()
    {
        string field = ACardSetsItsOwnTextTests.Sheet("src/web/LouisAgent.Web/Controls/Inputs/PillField.razor.scss");
        string rule = ACardSetsItsOwnTextTests.Mixin(field, ".pill-field {");

        Assert.That(rule, Does.Contain(BodysWords));
    }

    /// <summary>
    /// A plain tag writes in the theme's words for a tag (Louis's pick "C, a theme name for a tag's words"), which a
    /// card sets again as it does its other words.
    /// </summary>
    [Test]
    public void APlainTag_WritesInTheCardsWordsForATag()
    {
        string tag = ACardSetsItsOwnTextTests.Sheet("src/web/LouisAgent.Web/Controls/Labels/Tag.razor.scss");
        string rule = ACardSetsItsOwnTextTests.Mixin(tag, ".tag {");

        Assert.That(rule, Does.Contain("color: var(--web-tag-ink);"));
    }

    /// <summary>The booking slip writes in the body's words on its ground.</summary>
    [Test]
    public void TheBookingSlip_WritesInTheBodysWords()
    {
        string window = ACardSetsItsOwnTextTests.Sheet(
            "src/web/LouisAgent.Web/Controls/Site/Product/ProductWindow.razor.scss");
        string rule = ACardSetsItsOwnTextTests.Mixin(window, ".product-slip {");

        Assert.That(rule, Does.Contain(BodysWords));
    }
}
