using LouisAgent.Choices;
using LouisAgent.Identities.Guide;
using LouisAgent.Site.Components.Guide;
using LouisAgent.Web.Controls.Widget;
using LouisAgent.Web.Controls.Widget.Door;
using LouisAgent.Web.Storage;
using LouisAgent.Web.Text;
using LouisAgent.Web.Usage;
using Microsoft.Extensions.DependencyInjection;

namespace LouisAgent.Site.Tests.Components.Guide;

/// <summary>
/// The site's guide in a place of its own (F185.3): the same guide as the bar at the page's foot, standing always
/// open where the page puts it, such as the landing's lit window, and speaking the bar's own words.
/// </summary>
public class WindowGuideTests
{
    /// <summary>A context with what the widget asks for, over the stub API.</summary>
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
        ctx.Services.AddSingleton(new GuideDoor());
        return ctx;
    }

    /// <summary>The guide in the window stands in place, always open, and is the site's guide by name.</summary>
    [Test]
    public void TheGuideInTheWindow_StandsInPlace_AsTheSitesGuide()
    {
        using var ctx = Context();

        var widgets = ctx.Render<WindowGuide>().FindComponents<ChatWidget>();

        Assert.That(widgets, Has.Count.EqualTo(1));
        var widget = widgets.Single().Instance;
        Assert.Multiple(() =>
        {
            Assert.That(widget.Layout, Is.EqualTo(WidgetLayout.InPlace));
            Assert.That(widget.Identity, Is.EqualTo(GuideIdentityName.LouisAgentGuide.Wire()));
            Assert.That(widget.ShowWork, Is.False, "a visitor sees its words, not its tool calls or thinking");
        });
    }

    /// <summary>
    /// The window and the bar are one guide, so they say the same title, greeting and placeholder, read from one
    /// place.
    /// </summary>
    [Test]
    public void TheGuideInTheWindow_SpeaksTheBarsWords()
    {
        using var ctx = Context();

        var widgets = ctx.Render<WindowGuide>().FindComponents<ChatWidget>();
        var bar = ctx.Render<ExpertChat>().FindComponent<ChatWidget>().Instance;

        Assert.That(widgets, Has.Count.EqualTo(1));
        var window = widgets.Single().Instance;
        Assert.Multiple(() =>
        {
            Assert.That(window.Title, Is.EqualTo(bar.Title));
            Assert.That(window.Greeting, Is.EqualTo(bar.Greeting));
            Assert.That(window.Placeholder, Is.EqualTo(bar.Placeholder));
        });
    }
}
