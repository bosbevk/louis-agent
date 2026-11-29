using LouisAgent.Web.Controls.Widget;
using LouisAgent.Web.Controls.Widget.Door;
using LouisAgent.Web.Storage;
using LouisAgent.Web.Text;
using LouisAgent.Web.Usage;
using Microsoft.Extensions.DependencyInjection;

namespace LouisAgent.Web.Tests.Controls.Widget.Door;

/// <summary>
/// FX135, from Louis on louis-agent.dev: the guide moved him from a demo page to the home page, another layout, and the
/// guide there started folded, its talk not carried on ("the agentsession must be for the whole site", "except the
/// demos"). A site that keeps its guide hands every widget of an identity the same chat and the same state.
/// </summary>
public class GuideKeeperTests
{
    /// <summary>A context with what the widget asks for over the stub API, and the site's keeper.</summary>
    private static BunitContext Context(GuideKeeper keeper)
    {
        var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        var settings = new ChatSettings();
        var api = FixtureApi.Client(settings, out _);
        ctx.Services.AddSingleton(settings);
        ctx.Services.AddSingleton(api);
        ctx.Services.AddSingleton(new CurrencyState(api, ctx.JSInterop.JSRuntime));
        ctx.Services.AddSingleton(new ChatText());
        ctx.Services.AddSingleton(keeper);
        return ctx;
    }

    /// <summary>
    /// The guide opened and sized under one layout is open, the same size and on the same chat when the next layout
    /// draws it again; another identity's widget keeps its own.
    /// </summary>
    [Test]
    public void TheNextLayoutsGuide_IsOpen_TheSameSize_OnTheSameChat()
    {
        var keeper = new GuideKeeper();
        using var first = Context(keeper);
        var before = first.Render<ChatWidget>(p => p.Add(w => w.Identity, "guide"));
        before.Find("button.widget-button").Click();
        var kept = keeper.For("guide");
        kept.Size = ChatWindowSize.Maximised;
        before.Dispose();

        using var second = Context(keeper);
        var after = second.Render<ChatWidget>(p => p.Add(w => w.Identity, "guide"));

        Assert.Multiple(() =>
        {
            Assert.That(after.Find(".chat-widget").ClassList, Does.Contain("is-open"));
            Assert.That(after.Find(".widget-panel").ClassList, Does.Contain("is-max"));
            Assert.That(keeper.For("guide"), Is.SameAs(kept), "one guide for the whole site");
            Assert.That(keeper.For("acme").Open, Is.False, "another agent's widget keeps its own");
        });
    }

    /// <summary>
    /// F185.2, Louis's pick "The widget may name none": two widgets that name no identity (a site with no identity of
    /// its own, as the starter) share one kept guide, as two of one identity do, and it is none of a named one's.
    /// </summary>
    [Test]
    public void TwoWidgetsWithNoIdentity_ShareOneKeptGuide()
    {
        var keeper = new GuideKeeper();
        using var ctx = Context(keeper);
        ctx.Render<ChatWidget>();
        var kept = keeper.For(null);
        var runner = kept.Runner;
        ctx.Render<ChatWidget>();

        Assert.Multiple(() =>
        {
            Assert.That(keeper.For(null), Is.SameAs(kept), "one guide for no identity");
            Assert.That(kept.Runner, Is.Not.Null.And.SameAs(runner), "one talk for both widgets");
            Assert.That(kept, Is.Not.SameAs(keeper.For("guide")), "a named identity keeps its own");
        });
    }

    /// <summary>
    /// F185.2, Louis's pick "The widget may name none": a question from a widget that names none opens the session
    /// with no identity (null on the wire, not an empty name), so the API host's default agent answers.
    /// </summary>
    [Test]
    public void AWidgetWithNoIdentity_OpensTheSessionWithNone()
    {
        var settings = new ChatSettings();
        var api = FixtureApi.Client(settings, out var handler);
        using var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.Services.AddSingleton(settings);
        ctx.Services.AddSingleton(api);
        ctx.Services.AddSingleton(new CurrencyState(api, ctx.JSInterop.JSRuntime));
        ctx.Services.AddSingleton(new ChatText());
        var cut = ctx.Render<ChatWidget>();
        cut.Find("button.widget-button").Click();

        cut.Find("#composer-input").Input("Hello");
        cut.Find("button.send").Click();
        cut.WaitForState(() => cut.FindAll(".turn").Count > 0, TimeSpan.FromSeconds(10));

        var opened = handler.Requests.Single(r => r.Method == HttpMethod.Post && r.Url.EndsWith("/v1/sessions"));
        Assert.That(opened.Body, Does.Contain("\"identity\":null"));
    }
}
