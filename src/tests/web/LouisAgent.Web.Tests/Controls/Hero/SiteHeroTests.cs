using LouisAgent.Web.Controls.Bands;
using LouisAgent.Web.Controls.Hero;
using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Tests.Controls.Hero;

/// <summary>
/// A site's hero is the framework's (F118, ADR 0106): the topic, the headline, the summary, the note, the actions and
/// the aside are slots a site fills with its words, the layout is fixed here, and it marks itself as the page's top
/// in the section index.
/// </summary>
public class SiteHeroTests
{
    /// <summary>Every slot lands in its place, in order, and the hero puts "Top" on the page's list of areas.</summary>
    [Test]
    public void TheHero_DrawsItsSlots_AndMarksTheTop()
    {
        using var ctx = new BunitContext();
        var areas = new PageAreas();

        RenderFragment hero = builder =>
        {
            builder.OpenComponent<SiteHero>(0);
            builder.AddComponentParameter(1, nameof(SiteHero.Topic), "A framework");
            builder.AddComponentParameter(2, nameof(SiteHero.Headline),
                (RenderFragment)(b => b.AddMarkupContent(0, "Watch every turn.")));
            builder.AddComponentParameter(3, nameof(SiteHero.Summary),
                (RenderFragment)(b => b.AddMarkupContent(0, "What it does.")));
            builder.AddComponentParameter(4, nameof(SiteHero.Note),
                (RenderFragment)(b => b.AddMarkupContent(0, "Who made it.")));
            builder.AddComponentParameter(5, nameof(SiteHero.Actions),
                (RenderFragment)(b => b.AddMarkupContent(0, "<a class=\"btn\" href=\"/go\">Go</a>")));
            builder.AddComponentParameter(6, nameof(SiteHero.Aside),
                (RenderFragment)(b => b.AddMarkupContent(0, "<div class=\"live\">Live</div>")));
            builder.CloseComponent();
        };
        var cut = ctx.Render<CascadingValue<PageAreas>>(parameters =>
            parameters.Add(c => c.Value, areas).AddChildContent(hero));

        var section = cut.Find("section");
        var text = cut.Find(".hero-text").Children.Select(child => child.ClassName).ToList();
        Assert.Multiple(() =>
        {
            Assert.That(section.Id, Is.EqualTo("top"));
            Assert.That(section.ClassList, Is.EquivalentTo(new[] { "hero", "with-aside" }));
            Assert.That(text, Is.EqualTo(new[] { "topic", "chrome", "summary", "muted", "actions" }));
            Assert.That(cut.Find("h1.chrome").TextContent, Is.EqualTo("Watch every turn."));
            Assert.That(cut.Find(".actions a.btn").TextContent, Is.EqualTo("Go"));
            Assert.That(cut.Find(".hero-aside .live").TextContent, Is.EqualTo("Live"));
            Assert.That(areas.Items, Is.EqualTo(new[] { new IndexEntry("top", "Top") }));
        });
    }

    /// <summary>
    /// With only a headline, the hero is one column of words: no topic, no summary, no actions, no aside.
    /// </summary>
    [Test]
    public void WithOnlyAHeadline_OneColumn_AndNoEmptySlots()
    {
        using var ctx = new BunitContext();

        var cut = ctx.Render<SiteHero>(parameters => parameters
            .Add(hero => hero.Headline, "Just this."));

        var section = cut.Find("section");
        Assert.Multiple(() =>
        {
            Assert.That(section.ClassList, Is.EquivalentTo(new[] { "hero" }));
            Assert.That(cut.Find(".hero-text").Children.Select(child => child.ClassName),
                Is.EqualTo(new[] { "chrome" }));
            Assert.That(cut.FindAll(".hero-aside"), Is.Empty);
        });
    }

    /// <summary>
    /// A hero may open with a piece of art above its words and stand centred (F151.6): the art is the first thing in
    /// the words' column, and the section says it is centred, so what stands beside the words goes below them.
    /// </summary>
    [Test]
    public void WithArt_AndCentred_TheArtOpensTheWords_AndTheSectionSaysSo()
    {
        using var ctx = new BunitContext();

        var cut = ctx.Render<SiteHero>(parameters => parameters
            .Add(hero => hero.Headline, "Ask the website.")
            .Add(hero => hero.Art, "<span class=\"drawing\">o</span>")
            .Add(hero => hero.Centred, true));

        Assert.Multiple(() =>
        {
            Assert.That(cut.Find("section").ClassList, Is.EquivalentTo(new[] { "hero", "is-centred" }));
            Assert.That(cut.Find(".hero-text").Children.Select(child => child.ClassName),
                Is.EqualTo(new[] { "hero-art", "chrome" }));
            Assert.That(cut.Find(".hero-art .drawing").TextContent, Is.EqualTo("o"));
        });
    }

    /// <summary>
    /// A headline of short sentences may stand one to a line (the brand work of 2026-11-18, Louis's pick "One sentence
    /// per line"): each line is its own span, and the heading still reads as one sentence after another.
    /// </summary>
    [Test]
    public void AHeadlineInLines_StandsOneSentenceToALine()
    {
        using var ctx = new BunitContext();

        var cut = ctx.Render<SiteHero>(parameters => parameters
            .Add(hero => hero.Lines, new[] { "Your doors close at five.", "Your website doesn't." }));

        Assert.Multiple(() =>
        {
            Assert.That(cut.FindAll("h1 .headline-line").Select(line => line.TextContent),
                Is.EqualTo(new[] { "Your doors close at five.", "Your website doesn't." }));
            Assert.That(cut.Find("h1").TextContent, Is.EqualTo("Your doors close at five. Your website doesn't."));
            Assert.That(cut.Find("h1").ClassList, Does.Contain("in-lines"));
        });
    }

    /// <summary>
    /// A site may give its hero a class of its own, so its own sheet can draw a look such as a street behind it, and
    /// the class stands on the section after the layout's.
    /// </summary>
    [Test]
    public void ASitesClass_StandsOnTheSection_AfterTheLayouts()
    {
        using var ctx = new BunitContext();

        RenderFragment window = builder => builder.AddMarkupContent(0, "<div class=\"window\">Lit</div>");
        var cut = ctx.Render<SiteHero>(parameters => parameters
            .Add(hero => hero.Headline, "One")
            .Add(hero => hero.Aside, window)
            .Add(hero => hero.Class, "landing-street"));

        Assert.That(cut.Find("section").ClassList, Is.EqualTo(new[] { "hero", "with-aside", "landing-street" }));
    }

    /// <summary>
    /// A hero may stand on a ground (F185.3, Louis's pick "A Ground parameter, named by a class"): the section says
    /// so, so it runs edge to edge with room under its words, and the ground is drawn between the words and the aside
    /// with the site's class on it, as a picture a screen reader passes over. On a phone that order is the strip's.
    /// </summary>
    [Test]
    public void AGround_StandsBetweenTheWordsAndTheAside_WithTheSitesClass()
    {
        using var ctx = new BunitContext();

        RenderFragment window = builder => builder.AddMarkupContent(0, "<div class=\"window\">Lit</div>");
        var cut = ctx.Render<SiteHero>(parameters => parameters
            .Add(hero => hero.Headline, "One")
            .Add(hero => hero.Aside, window)
            .Add(hero => hero.Ground, "street"));

        var section = cut.Find("section");
        Assert.Multiple(() =>
        {
            Assert.That(section.ClassList, Is.EqualTo(new[] { "hero", "with-aside", "has-ground" }));
            Assert.That(section.Children.Select(child => child.ClassName),
                Is.EqualTo(new[] { "hero-text", "hero-ground street", "hero-aside" }));
            Assert.That(cut.FindAll(".hero-ground[aria-hidden='true']"), Has.Count.EqualTo(1));
        });
    }

    /// <summary>Without a ground the hero stays in the page's column, and draws none.</summary>
    [Test]
    public void WithoutAGround_TheHeroDrawsNone()
    {
        using var ctx = new BunitContext();

        var cut = ctx.Render<SiteHero>(parameters => parameters.Add(hero => hero.Headline, "One"));

        Assert.Multiple(() =>
        {
            Assert.That(cut.Find("section").ClassList, Does.Not.Contain("has-ground"));
            Assert.That(cut.FindAll(".hero-ground"), Is.Empty);
        });
    }

    /// <summary>An announcement, such as an offer, stands last in the words, after the buttons.</summary>
    [Test]
    public void AnAnnouncement_StandsAfterTheButtons()
    {
        using var ctx = new BunitContext();

        RenderFragment buttons = builder => builder.AddMarkupContent(0, "<a class=\"btn\">Ask</a>");
        RenderFragment offer = builder => builder.AddMarkupContent(0, "<a class=\"offer\">Two free websites</a>");
        var cut = ctx.Render<SiteHero>(parameters => parameters
            .Add(hero => hero.Headline, "One")
            .Add(hero => hero.Actions, buttons)
            .Add(hero => hero.Announcement, offer));

        Assert.That(cut.Find(".hero-text").Children.Select(child => child.ClassName),
            Is.EqualTo(new[] { "chrome", "actions", "hero-announcement" }));
    }
}
