using LouisAgent.Site.Pages;

namespace LouisAgent.Site.Tests.Components.Landing;

/// <summary>
/// The landing tells one story to the owner of a small business, with one next step, to ask for a website (F185.3):
/// the hero, the demos, where it runs, and a last strip that speaks to a business.
/// </summary>
public class LandingStoryTests
{
    /// <summary>
    /// The sections, in the order a buyer meets them (F185.3, Louis's pick 1, "The five, plus where it runs"): the
    /// brand, custom agents, who builds it, what it does and the tape have left the landing.
    /// </summary>
    [Test]
    public void TheLanding_TellsItsStory_OfferFirst()
    {
        using var ctx = new BunitContext();

        var cut = ctx.Render<HomePage>();

        Assert.That(cut.FindAll("section").Select(section => section.Id),
            Is.EqualTo(new[] { "top", "demos", "for-you", "contact" }));
    }

    /// <summary>
    /// The hero no longer draws the agent's mark in its four states (F185.3, Louis's pick 6, "On the theme page,
    /// beside the looks"): the theme page shows them, and the landing's tape is gone with them.
    /// </summary>
    [Test]
    public void TheHero_NoLongerDrawsTheMarksStates()
    {
        using var ctx = new BunitContext();

        var cut = ctx.Render<HomePage>();

        Assert.Multiple(() =>
        {
            Assert.That(cut.FindAll(".mark-states"), Is.Empty);
            Assert.That(cut.FindAll("section#top .hero-art"), Is.Empty);
            Assert.That(cut.FindAll(".tape"), Is.Empty);
        });
    }

    /// <summary>
    /// FX227: the offer of two free websites is closed (Louis, 2026-11-23: "remove this then asap"), so the hero ends
    /// at its two buttons and no line under them leads anywhere.
    /// </summary>
    [Test]
    public void TheHero_EndsAtItsButtons_WithNoLineUnderThem()
    {
        using var ctx = new BunitContext();

        var hero = ctx.Render<HomePage>().Find("section#top");

        Assert.That(hero.QuerySelectorAll("a.announcement-strip"), Is.Empty);
    }

    /// <summary>
    /// Where it runs, for an owner (the rewrite of 2026-11-18): we host it, or a bigger business keeps it on its own
    /// servers, and the data stays where it is put, three cards.
    /// </summary>
    [Test]
    public void WhereItRuns_IsHostedHere_OrOnYourOwnServers()
    {
        using var ctx = new BunitContext();

        var band = ctx.Render<HomePage>().Find("section#for-you");

        Assert.Multiple(() =>
        {
            Assert.That(band.QuerySelector("h2")!.TextContent, Is.EqualTo("Your data stays in South Africa."));
            Assert.That(band.QuerySelectorAll(".tiles article h3").Select(title => title.TextContent),
                Is.EqualTo(new[] { "We host it", "Or on your own servers", "Your data" }));
        });
    }

    /// <summary>
    /// The demos band fans out the three businesses, each a way into its demo (FX162, the design's fan).
    /// </summary>
    [Test]
    public void TheDemosBand_LeadsToEachDemo()
    {
        using var ctx = new BunitContext();

        var band = ctx.Render<HomePage>().Find("section#demos");

        Assert.That(band.QuerySelectorAll(".shot-fan a").Select(shot => shot.GetAttribute("href")),
            Is.EqualTo(new[] { "/law-practice-demo", "/guesthouse-demo", "/restaurant-demo" }));
    }

    /// <summary>
    /// The last strip speaks to a business with no price on it (Louis: "a request to the ai to take their details and
    /// a link to our contact page, I do quotes on request"): a button that asks the agent to take the visitor's
    /// details, and a link to the contact page.
    /// </summary>
    [Test]
    public void TheLastStrip_AsksTheAgent_OrLeadsToContact()
    {
        using var ctx = new BunitContext();

        var strip = ctx.Render<HomePage>().Find("section#contact");

        Assert.Multiple(() =>
        {
            Assert.That(strip.TextContent, Does.Contain("business").And.Contain("after a short call"));
            Assert.That(strip.TextContent, Does.Not.Contain("R500").And.Not.Contain("Louis"));
            Assert.That(strip.QuerySelector("button.btn")!.TextContent, Is.EqualTo("Leave your details"));
            Assert.That(strip.QuerySelector("a[href='/contact']")!.TextContent, Is.EqualTo("Write to us"));
        });
    }
}
