using LouisAgent.Starter.Pages;
using LouisAgent.Web.Components.Arrival;
using LouisAgent.Web.Controls.Site.Meta;
using LouisAgent.Web.Controls.Widget;
using LouisAgent.Web.Storage;
using LouisAgent.Web.Text;
using LouisAgent.Web.Usage;
using Microsoft.Extensions.DependencyInjection;

namespace LouisAgent.Starter.Tests;

/// <summary>
/// The starter's landing says what it is about (F121), so a site made from it is served to a search engine with its
/// own description from its first deploy; the site's owner rewrites it with the page. It also shows the guide in a
/// place of its own (F185.2), with no identity named, since the starter has none.
/// </summary>
public class StarterLandingTests
{
    /// <summary>A context with what the guide in the landing asks for, over the stub API.</summary>
    private static BunitContext Context()
    {
        var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        var settings = new ChatSettings();
        var api = FixtureApi.Client(settings);
        ctx.Services.AddSingleton(settings);
        ctx.Services.AddSingleton(api);
        ctx.Services.AddSingleton(new CurrencyState(api, ctx.JSInterop.JSRuntime));
        ctx.Services.AddSingleton(new ChatText());
        return ctx;
    }

    /// <summary>The landing declares one description, which the framework serves in the page's head.</summary>
    [Test]
    public void TheLanding_DeclaresItsDescription()
    {
        using var ctx = Context();

        var cut = ctx.Render<LandingPage>();

        Assert.That(cut.FindComponents<PageHead>().Single().Instance.Description, Does.Contain("louis-agent"));
    }

    /// <summary>
    /// F185.2: the landing puts its guide in a place of its own, always open there, and names no identity, since the
    /// starter's agent is the host's default.
    /// </summary>
    [Test]
    public void TheLanding_PutsItsGuideInAPlaceOfItsOwn()
    {
        using var ctx = Context();

        var cut = ctx.Render<LandingPage>();

        var widget = cut.FindComponents<ChatWidget>().Single().Instance;
        Assert.Multiple(() =>
        {
            Assert.That(widget.Layout, Is.EqualTo(WidgetLayout.InPlace));
            Assert.That(widget.Identity, Is.Null);
            Assert.That(cut.Find(".start-guide .widget-panel").ClassList, Does.Contain("is-in-place"));
            Assert.That(cut.Find(".start-guide").ClassList, Does.Contain("is-filled"), "the guide fills its box");
            Assert.That(cut.FindAll("#composer-input"), Has.Count.EqualTo(1));
        });
    }

    /// <summary>Somebody who changed home or company lands here and is told where they are.</summary>
    [Test]
    public void TheLanding_SaysWhereAPersonIsNow()
    {
        using var ctx = Context();

        var cut = ctx.Render<LandingPage>();

        Assert.That(cut.FindComponents<ArrivalNotice>(), Has.Count.EqualTo(1));
    }
}
