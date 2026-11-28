using LouisAgent.Web.Controls.Hero;

namespace LouisAgent.Web.Tests.Controls.Hero;

/// <summary>
/// A business's hero: its line, a note and a call to action, beside its photo with a badge on it, or beside a scene
/// drawn for it when it has no photo; nothing beside it when it has neither.
/// </summary>
public class PhotoHeroTests
{
    [Test]
    public void AHeroWithAPhoto_ShowsItsWords_AndThePhotoWithItsBadge()
    {
        using var ctx = new BunitContext();

        var hero = ctx.Render<PhotoHero>(p => p
            .Add(h => h.Line, "Fresh before seven.").Add(h => h.Note, "Open every day.").Add(h => h.Action, "Order")
            .Add(h => h.Photo, "bakery.webp").Add(h => h.PhotoAlt, "The counter")
            .Add(h => h.Badge, "<b>The Bakery</b>").Add(h => h.Class, "mock-hero"));

        var root = hero.Find("div.photo-hero");
        Assert.Multiple(() =>
        {
            Assert.That(root.ClassList, Does.Contain("mock-hero"));
            Assert.That(root.QuerySelector("p.photo-hero-line")!.TextContent, Is.EqualTo("Fresh before seven."));
            Assert.That(root.QuerySelector("p.photo-hero-note")!.TextContent, Is.EqualTo("Open every day."));
            Assert.That(root.QuerySelector(".photo-hero-action")!.TextContent, Is.EqualTo("Order"));
            Assert.That(root.QuerySelector(".photo-hero-scene.is-photo img.photo-hero-photo")!.GetAttribute("alt"),
                Is.EqualTo("The counter"));
            Assert.That(root.QuerySelector(".photo-hero-scene .photo-hero-badge b")!.TextContent,
                Is.EqualTo("The Bakery"));
        });
    }

    [Test]
    public void AHeroWithoutAPhoto_ShowsItsScene_OrNothingBesideIt()
    {
        using var ctx = new BunitContext();

        var drawn = ctx.Render<PhotoHero>(p => p.Add(h => h.Line, "Fresh.").Add(h => h.Scene, "<svg class=\"oven\"/>"));
        var plain = ctx.Render<PhotoHero>(p => p.Add(h => h.Line, "Fresh."));

        Assert.Multiple(() =>
        {
            Assert.That(drawn.Find(".photo-hero-scene").GetAttribute("aria-hidden"), Is.EqualTo("true"));
            Assert.That(drawn.FindAll(".photo-hero-scene svg.oven, .is-photo"), Has.Count.EqualTo(1));
            Assert.That(plain.FindAll(".photo-hero-scene, .photo-hero-note, .photo-hero-action"), Is.Empty);
        });
    }
}
