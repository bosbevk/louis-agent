using LouisAgent.Web.Controls.Bands;
using LouisAgent.Web.Controls.Bands.Body;

namespace LouisAgent.Web.Tests.Controls.Bands;

/// <summary>
/// A band is one named area of a site's page (F117, ADR 0106): a section that must have an id, with a topic over its
/// content, so every area on every site is named because the framework insists, and the guide can send a visitor to it.
/// </summary>
public class BandTests
{
    /// <summary>
    /// The id is on the section, the topic opens its body, the content follows, and the classes a site adds come
    /// along.
    /// </summary>
    [Test]
    public void ABand_IsANamedSection_WithItsKicker()
    {
        using var ctx = new BunitContext();

        var cut = ctx.Render<Band>(parameters => parameters
            .Add(band => band.Id, "levels")
            .Add(band => band.Topic, "The three that exist")
            .Add(band => band.Class, "stands-on reveal")
            .AddChildContent("<h2>Level 0, 1 and 2</h2>"));

        var section = cut.Find("section");
        var body = cut.Find("section > .band-body");
        Assert.Multiple(() =>
        {
            Assert.That(section.Id, Is.EqualTo("levels"));
            Assert.That(section.ClassList, Is.EquivalentTo(new[] { "band", "stands-on", "reveal" }));
            Assert.That(body.FirstElementChild!.ClassName, Is.EqualTo("topic"));
            Assert.That(body.FirstElementChild!.TextContent, Is.EqualTo("The three that exist"));
            Assert.That(body.QuerySelector("h2")!.TextContent, Is.EqualTo("Level 0, 1 and 2"));
        });
    }

    /// <summary>
    /// F169.3: a band given a mark draws it before its topic, hidden from a screen reader since the page's name is said
    /// elsewhere (Louis's pick A, "a Mark slot on the section"); a band given none draws nothing there.
    /// </summary>
    [Test]
    public void ABandGivenAMark_DrawsItBeforeItsTopic_AndOneGivenNoneDrawsNothing()
    {
        using var ctx = new BunitContext();

        var marked = ctx.Render<Band>(parameters => parameters
            .Add(band => band.Id, "top")
            .Add(band => band.Topic, "The framework")
            .Add(band => band.Mark, "<span class=\"orb\"></span>")
            .Add(band => band.ChildContent, "<p>Content</p>"));
        var plain = ctx.Render<Band>(parameters => parameters
            .Add(band => band.Id, "next")
            .Add(band => band.Topic, "The next"));
        var first = marked.Find("section > .band-body").FirstElementChild!;

        Assert.Multiple(() =>
        {
            Assert.That(first.ClassName, Is.EqualTo("band-mark"));
            Assert.That(first.GetAttribute("aria-hidden"), Is.EqualTo("true"));
            Assert.That(first.QuerySelector(".orb"), Is.Not.Null);
            Assert.That(first.NextElementSibling!.ClassName, Is.EqualTo("topic"));
            Assert.That(plain.FindAll(".band-mark"), Is.Empty);
        });
    }

    /// <summary>
    /// A band's head runs straight into its content, with no line under it (Louis: "remove all these header lines").
    /// </summary>
    [Test]
    public void ABandsHead_HasNoLineUnderIt()
    {
        using var ctx = new BunitContext();

        var headed = ctx.Render<Band>(parameters => parameters
            .Add(band => band.Id, "does")
            .Add(band => band.Title, "What it does.")
            .Add(band => band.Summary, "Four things.")
            .AddChildContent("<div class=\"cards\"></div>"));

        Assert.That(headed.Find(".summary").NextElementSibling!.ClassName, Is.EqualTo("cards"));
    }

    /// <summary>
    /// A band carries its own pager, hidden (F118, Louis's option 2): on a page of slides, a band with more than a
    /// screen of content is paged sideways by the frame's module, which shows the pager and fills in "1 / 3"; the
    /// buttons are named for a screen reader.
    /// </summary>
    [Test]
    public void ABand_CarriesAHiddenPager()
    {
        using var ctx = new BunitContext();

        var cut = ctx.Render<Band>(parameters => parameters
            .Add(band => band.Id, "parts").AddChildContent("<p>Long.</p>"));

        var pager = cut.Find("section > .band-pager");
        var steps = pager.QuerySelectorAll("button.band-page");
        Assert.Multiple(() =>
        {
            Assert.That(pager.HasAttribute("hidden"), Is.True);
            Assert.That(steps.Select(b => b.GetAttribute("data-step")), Is.EqualTo(new[] { "-1", "1" }));
            Assert.That(steps.Select(b => b.GetAttribute("aria-label")),
                Is.EqualTo(new[] { "Previous page", "Next page" }));
            Assert.That(pager.QuerySelector(".band-pages"), Is.Not.Null);
        });
    }

    /// <summary>
    /// Without a class of its own, the section is a plain band; without a topic, a strip, it has none.
    /// </summary>
    [Test]
    public void ABand_WithoutAClassOrAKicker_IsAPlainNamedSection()
    {
        using var ctx = new BunitContext();

        var cut = ctx.Render<Band>(parameters => parameters
            .Add(band => band.Id, "contact").AddChildContent("<h2>Get in touch</h2>"));

        Assert.Multiple(() =>
        {
            Assert.That(cut.Find("section").GetAttribute("class"), Is.EqualTo("band"));
            Assert.That(cut.FindAll(".topic"), Is.Empty);
            Assert.That(cut.Find("section").Id, Is.EqualTo("contact"));
        });
    }

    /// <summary>
    /// A band that must stay whole is never paged (F122, Louis on the triage demo: "this must be one section"): it
    /// says so on the section, and the frame's module leaves it unpaged however tall it is; by default a band pages.
    /// </summary>
    [Test]
    public void ABandThatMustStayWhole_SaysSo()
    {
        using var ctx = new BunitContext();

        var whole = ctx.Render<Band>(parameters => parameters
            .Add(band => band.Id, "top").Add(band => band.Paged, false));
        var paged = ctx.Render<Band>(parameters => parameters.Add(band => band.Id, "top"));

        Assert.Multiple(() =>
        {
            Assert.That(whole.Find("section").HasAttribute("data-whole"), Is.True);
            Assert.That(paged.Find("section").HasAttribute("data-whole"), Is.False);
        });
    }

    /// <summary>
    /// F185.2: a band whose body fills says so with its class, so its last part can take the band's height, as a
    /// guide in a place of its own does; by default a band's content stands at its own height.
    /// </summary>
    [Test]
    public void ABandWhoseBodyFills_SaysSo_AndOneByDefaultDoesNot()
    {
        using var ctx = new BunitContext();

        var filled = ctx.Render<Band>(parameters => parameters
            .Add(band => band.Id, "guide").Add(band => band.Body, BandBody.Fill).Add(band => band.Class, "start-guide"));
        var natural = ctx.Render<Band>(parameters => parameters.Add(band => band.Id, "top"));

        Assert.Multiple(() =>
        {
            Assert.That(filled.Find("section").ClassList,
                Is.EquivalentTo(new[] { "band", "is-filled", "d-flex", "flex-column", "start-guide" }),
                "its parts stand in one column, by Bootstrap's classes");
            Assert.That(natural.Find("section").ClassList, Does.Not.Contain("is-filled"));
        });
    }
}
