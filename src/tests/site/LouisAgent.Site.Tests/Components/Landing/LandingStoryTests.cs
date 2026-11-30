using LouisAgent.Choices;
using LouisAgent.Identities.Guide;
using LouisAgent.Site.Components.Showroom.Windows;
using LouisAgent.Site.Content.Landing;
using LouisAgent.Site.Pages;
using LouisAgent.Site.Tests.Pages;
using LouisAgent.Web.Controls.Hero;
using LouisAgent.Web.Controls.Widget;

namespace LouisAgent.Site.Tests.Components.Landing;

/// <summary>
/// The landing tells one story to the owner of a small business, with one next step, to ask for a website (F185.3):
/// the hero, the demos, where it runs, and a last strip that speaks to a business.
/// </summary>
public class LandingStoryTests
{
    /// <summary>The street by day, where the site keeps it.</summary>
    private const string MorningPicture = "src/site/LouisAgent.Site/wwwroot/images/landing/street-morning.svg";

    /// <summary>Where the site's pictures are served from, so a picture's address finds its file.</summary>
    private const string SiteRoot = "src/site/LouisAgent.Site/wwwroot";

    /// <summary>The most a demo's photograph may weigh, in bytes, so the landing stays light.</summary>
    private const long LargestPhotograph = 150 * 1024;

    /// <summary>
    /// The hero is the street after closing time (F185.3, Louis's pick 2, "The window is its own piece"): the hero
    /// stands on the street as its ground, named by the site's class, and the guesthouse's lit window stands beside
    /// the words with the guide in place inside it, always open, and the guesthouse demo's own first question under it.
    /// </summary>
    [Test]
    public void TheHero_IsTheStreet_WithTheGuideInTheLitWindow()
    {
        using var ctx = SitePageContext.Create();

        var cut = ctx.Render<HomePage>();

        var windows = cut.FindComponents<ShopWindow>();
        Assert.That(windows, Has.Count.EqualTo(2), "the street's lit window, and the next step's");
        var window = windows[0];
        var guides = window.FindComponents<ChatWidget>();
        Assert.That(guides, Has.Count.EqualTo(1), "the guide stands in the window");
        Assert.Multiple(() =>
        {
            Assert.That(cut.FindAll("section#top.has-ground > .hero-ground.landing-street"), Has.Count.EqualTo(1));
            Assert.That(cut.FindAll("section#top .hero-aside .shop-window"), Has.Count.EqualTo(1));
            Assert.That(window.Instance.Sign, Is.EqualTo("Seemeeu Guesthouse"));
            Assert.That(window.Instance.Note, Is.EqualTo(SiteWindowTalks.Seemeeu.Question));
            Assert.That(guides.Single().Instance.Layout, Is.EqualTo(WidgetLayout.InPlace));
            Assert.That(guides.Single().Instance.Identity, Is.EqualTo(GuideIdentityName.LouisAgentGuide.Wire()));
            Assert.That(window.FindAll(".shop-window-pane #composer-input"), Has.Count.EqualTo(1));
        });
    }

    /// <summary>
    /// The sections, in the order a buyer meets them (F185.3, Louis's pick 1, "The five, plus where it runs"): the
    /// street, the morning after, the demos, how it works, where it runs and the last strip. The guide's panel in the
    /// lit window is a dialog, not a section of the page, so it is left out.
    /// </summary>
    [Test]
    public void TheLanding_TellsItsStory_OfferFirst()
    {
        using var ctx = SitePageContext.Create();

        var cut = ctx.Render<HomePage>();

        Assert.That(cut.FindAll("section:not([role=dialog])").Select(section => section.Id),
            Is.EqualTo(new[] { "top", "morning", "demos", "how", "for-you", "contact" }));
    }

    /// <summary>
    /// How it works (F185.3, Louis's words "Three steps, and you try it first."): three tiles, each a drawing from
    /// its file and its sentence, in the order the work goes.
    /// </summary>
    [Test]
    public void HowItWorks_IsThreeSteps_EachADrawingAndItsSentence()
    {
        using var ctx = SitePageContext.Create();

        var band = ctx.Render<HomePage>().Find("section#how");

        Assert.Multiple(() =>
        {
            Assert.That(band.QuerySelector("h2")!.TextContent, Is.EqualTo("Three steps, and you try it first."));
            Assert.That(band.QuerySelectorAll(".tiles article img.mark-image.landing-step")
                    .Select(img => img.GetAttribute("src")),
                Is.EqualTo(LandingWords.HowItWorks.InOrder.Select(step => step.Drawing)));
            Assert.That(band.QuerySelectorAll(".tiles article p").Select(p => p.TextContent.Trim()),
                Is.EqualTo(LandingWords.HowItWorks.InOrder.Select(step => step.Text)));
        });
    }

    /// <summary>Each step's drawing is a file the site ships, so the tiles never draw a broken image.</summary>
    [Test]
    public void EachStepsDrawing_IsOnDisk() =>
        Assert.Multiple(() =>
        {
            foreach (var step in LandingWords.HowItWorks.InOrder)
            {
                Assert.That(File.Exists(Path.Combine(TestPaths.RepoRoot, SiteRoot, step.Drawing)), Is.True,
                    step.Drawing);
            }
        });

    /// <summary>
    /// The morning after (F185.3, Louis's words "In the morning, the request is waiting."): the same street by day,
    /// drawn from its file, and the guesthouse's request on a panel, one fact for each part of it, in its order.
    /// </summary>
    [Test]
    public void TheMorning_ShowsTheStreetByDay_AndTheRequestWaiting()
    {
        using var ctx = SitePageContext.Create();

        var band = ctx.Render<HomePage>().Find("section#morning");

        Assert.Multiple(() =>
        {
            Assert.That(band.QuerySelector("h2")!.TextContent, Is.EqualTo("In the morning, the request is waiting."));
            Assert.That(band.QuerySelector("p.summary")!.TextContent,
                Is.EqualTo("Who asked, what for and how to reach them, sent once they said yes."));
            Assert.That(band.QuerySelector("img.mark-image")?.GetAttribute("src"),
                Is.EqualTo("images/landing/street-morning.svg"));
            Assert.That(band.QuerySelectorAll(".panel .fact b").Select(fact => fact.TextContent),
                Is.EqualTo(LandingWords.Morning.InOrder.Select(fact => fact.Value)));
            Assert.That(band.QuerySelectorAll(".panel .fact span").Select(fact => fact.TextContent),
                Is.EqualTo(LandingWords.Morning.InOrder.Select(fact => fact.Label)));
        });
    }

    /// <summary>
    /// The morning street carries the site's class (Louis's pick "Crop around the guesthouse", 2026-11-30), so on a
    /// phone the landing's partial can crop it around the guesthouse instead of shrinking it to an unreadable strip.
    /// </summary>
    [Test]
    public void TheMorningsPicture_CarriesItsClass()
    {
        using var ctx = SitePageContext.Create();

        var picture = ctx.Render<HomePage>().Find("section#morning img.mark-image");

        Assert.That(picture.ClassList, Does.Contain("landing-morning"));
    }

    /// <summary>
    /// The morning's band carries the site's class, so on a phone the landing's partial can let a long fact, such as
    /// the guest's address, break inside its panel instead of running past the panel's edge.
    /// </summary>
    [Test]
    public void TheMorningsBand_CarriesItsClass()
    {
        using var ctx = SitePageContext.Create();

        var band = ctx.Render<HomePage>().Find("section#morning");

        Assert.That(band.ClassList, Does.Contain("landing-morning-band"));
    }

    /// <summary>The morning's picture is a file the site ships, so the page never draws a broken image.</summary>
    [Test]
    public void TheMorningsPicture_IsOnDisk() =>
        Assert.That(File.Exists(Path.Combine(TestPaths.RepoRoot, MorningPicture)), Is.True);

    /// <summary>
    /// The hero no longer draws the agent's mark in its four states (F185.3, Louis's pick 6, "On the theme page,
    /// beside the looks"): the theme page shows them, and the landing's tape is gone with them.
    /// </summary>
    [Test]
    public void TheHero_NoLongerDrawsTheMarksStates()
    {
        using var ctx = SitePageContext.Create();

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
        using var ctx = SitePageContext.Create();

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
        using var ctx = SitePageContext.Create();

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
        using var ctx = SitePageContext.Create();

        var band = ctx.Render<HomePage>().Find("section#demos");

        Assert.That(band.QuerySelectorAll(".shot-fan a").Select(shot => shot.GetAttribute("href")),
            Is.EqualTo(new[] { "/law-practice-demo", "/guesthouse-demo", "/restaurant-demo" }));
    }

    /// <summary>
    /// Watch one work (F185.3, Louis's pick 5, the demos keep today's words): its heading and line stay as they
    /// were, and each demo in the fan is a photograph of its business's own website, from the landing's words.
    /// </summary>
    [Test]
    public void TheDemosBand_KeepsItsWords_AndShowsEachDemosWebsite()
    {
        using var ctx = SitePageContext.Create();

        var band = ctx.Render<HomePage>().Find("section#demos");

        Assert.Multiple(() =>
        {
            Assert.That(band.QuerySelector("h2")!.TextContent,
                Is.EqualTo("Three businesses. Watch their agents work."));
            Assert.That(band.QuerySelector("p.summary")!.TextContent, Is.EqualTo(
                "The businesses are made up. The agents are real. Watch a recorded run, then try one yourself."));
            Assert.That(band.QuerySelectorAll(".shot-fan img").Select(photo => photo.GetAttribute("src")),
                Is.EqualTo(new[]
                {
                    "images/showroom/koringland-site.webp", "images/showroom/seemeeu-site.webp",
                    "images/showroom/wheatfield-site.webp"
                }));
        });
    }

    /// <summary>
    /// Each demo's photograph is a file the site ships, small enough for the landing, so the fan never draws a
    /// broken image or a heavy one.
    /// </summary>
    [Test]
    public void EachDemosPhotograph_IsOnDisk_AndSmall()
    {
        var files = LandingWords.Demos.InOrder
            .Select(shot => new FileInfo(Path.Combine(TestPaths.RepoRoot, SiteRoot, shot.Image)))
            .ToList();

        Assert.Multiple(() =>
        {
            foreach (var file in files)
            {
                Assert.That(file.Exists, Is.True, file.Name);
                Assert.That(file.Exists ? file.Length : 0, Is.LessThan(LargestPhotograph), file.Name);
            }
        });
    }

    /// <summary>
    /// The next step (F185.3, Louis's words "Ask for a website like this one.", with today's two buttons) speaks to a
    /// business with no price on it (Louis: "a request to the ai to take their details and a link to our contact
    /// page, I do quotes on request"). Its two buttons, one that asks the agent to take the visitor's details and a
    /// link to the contact page, stand in a second lit window, the guesthouse's again.
    /// </summary>
    [Test]
    public void TheNextStep_AsksForAWebsite_FromASecondLitWindow()
    {
        using var ctx = SitePageContext.Create();

        var strip = ctx.Render<HomePage>().Find("section#contact");

        var pane = strip.QuerySelector(".shop-window.landing-ask-window .shop-window-pane");
        Assert.That(pane, Is.Not.Null, "the buttons stand in a lit window");
        Assert.Multiple(() =>
        {
            Assert.That(strip.QuerySelector("h2")!.TextContent, Is.EqualTo("Ask for a website like this one."));
            Assert.That(strip.TextContent, Does.Contain("business").And.Contain("after a short call"));
            Assert.That(strip.TextContent, Does.Not.Contain("R500").And.Not.Contain("Louis"));
            Assert.That(strip.QuerySelector(".shop-window-sign")!.TextContent, Is.EqualTo("Seemeeu Guesthouse"));
            Assert.That(pane!.QuerySelector("button.btn")!.TextContent, Is.EqualTo("Leave your details"));
            Assert.That(pane.QuerySelector("a[href='/contact']")!.TextContent, Is.EqualTo("Write to us"));
        });
    }
}
