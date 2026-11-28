using LouisAgent.Web.Controls.Cards;
using LouisAgent.Web.Controls.Sections;

namespace LouisAgent.Web.Tests.Controls.Sections;

/// <summary>
/// A part of a page with its photo: a section's heading and words beside its photo with its cards under them, and a
/// card with its photo, title, note, words and action; each named by its place, so an agent can show it.
/// </summary>
public class PhotoSectionTests
{
    [Test]
    public void ASection_HoldsItsHeadingWordsAndPhoto_AndItsCardsUnder()
    {
        using var ctx = new BunitContext();

        var section = ctx.Render<PhotoSection>(p => p
            .Add(part => part.Heading, "Our rooms").Add(part => part.Photo, "rooms.webp")
            .Add(part => part.Place, "/rooms")
            .Add(part => part.Class, "mock-section").Add(part => part.Cards, "<article>x</article>")
            .AddChildContent("<p>Three rooms.</p>"));

        var root = section.Find("section.photo-section");
        Assert.Multiple(() =>
        {
            Assert.That(root.ClassList, Does.Contain("mock-section").And.Contain("has-photo"));
            Assert.That(root.GetAttribute("data-place"), Is.EqualTo("/rooms"));
            Assert.That(section.Find(".photo-section-photo img").GetAttribute("alt"), Is.EqualTo("Our rooms"));
            Assert.That(section.Find("h3.photo-section-heading").TextContent, Is.EqualTo("Our rooms"));
            Assert.That(section.Find(".photo-section-words p").TextContent, Is.EqualTo("Three rooms."));
            Assert.That(section.Find(".photo-section-cards article").TextContent, Is.EqualTo("x"));
        });
    }

    [Test]
    public void ACard_HoldsItsPhotoTitleNoteAndWords_AndItsAction()
    {
        using var ctx = new BunitContext();

        var card = ctx.Render<PhotoCard>(p => p
            .Add(part => part.Title, "Garden room").Add(part => part.Note, "R1 200").Add(part => part.Photo, "g.webp")
            .Add(part => part.Place, "/rooms/garden").Add(part => part.Class, "mock-card")
            .Add(part => part.Action, "<button>Read more</button>").AddChildContent("A view of the hills."));
        var plain = ctx.Render<PhotoCard>(p => p.Add(part => part.Title, "Breakfast"));

        Assert.Multiple(() =>
        {
            Assert.That(card.Find("article.photo-card").ClassList, Does.Contain("mock-card"));
            Assert.That(card.Find("article").GetAttribute("data-place"), Is.EqualTo("/rooms/garden"));
            Assert.That(card.Find("img.photo-card-photo").GetAttribute("loading"), Is.EqualTo("lazy"));
            Assert.That(card.Find(".photo-card-title").TextContent, Is.EqualTo("Garden room"));
            Assert.That(card.Find(".photo-card-note").TextContent, Is.EqualTo("R1 200"));
            Assert.That(card.Find("p.photo-card-words").TextContent, Is.EqualTo("A view of the hills."));
            Assert.That(card.Find("button").TextContent, Is.EqualTo("Read more"));
            Assert.That(plain.FindAll("img, p, button"), Is.Empty);
        });
    }
}
