using LouisAgent.Web.Controls.Widget;
using LouisAgent.Web.Controls.Widget.Door;
using LouisAgent.Web.Controls.Widget.Pieces;
using static LouisAgent.Web.Tests.Controls.Widget.Layouts.ChatWidgetInPlaceTests;

namespace LouisAgent.Web.Tests.Controls.Widget.Pieces;

/// <summary>
/// A page with two widgets of one guide, the site's own and one in a place, has one click watch for both. Whichever
/// widget's watch hears a pick, the guide's answer comes up where the visitor is.
/// </summary>
public class PickedPieceWithTwoGuidesTests
{
    /// <summary>
    /// The site's widget and the guide in place on one kept guide, the place seen and then scrolled away from, so the
    /// site's widget answers again as the folded button.
    /// </summary>
    private static (IRenderedComponent<ChatWidget> Site, IRenderedComponent<ChatWidget> InPlace) ScrolledPastThePlace(
        BunitContext ctx, BunitJSModuleInterop module, WidgetLayout site)
    {
        module.SetupVoid("watchPlace", _ => true).SetVoidResult();
        var widgets = (Site: Guide(ctx, site), InPlace: Guide(ctx, WidgetLayout.InPlace));
        PlaceSeen(widgets.InPlace, module, inView: true);
        PlaceSeen(widgets.InPlace, module, inView: false);
        return widgets;
    }

    /// <summary>
    /// The place is out of sight and its watch hears a pick: the site's widget stands as the site placed it again,
    /// so the answer is in front of the visitor.
    /// </summary>
    [TestCase(WidgetLayout.Bar, ".agent-bar")]
    [TestCase(WidgetLayout.Corner, ".chat-widget.is-open .widget-panel")]
    public void ThePlaceIsOutOfSight_APickItsWatchHears_OpensTheSitesWidget(WidgetLayout layout, string standing)
    {
        using var ctx = SharedContext(new GuideDoor(), out _, out var module);
        var (site, inPlace) = ScrolledPastThePlace(ctx, module, layout);

        inPlace.InvokeAsync(() => inPlace.FindComponent<PieceWatch>().Instance.Pick("we-host-it", "We host it"));

        site.WaitForAssertion(() => Assert.That(site.FindAll(standing), Has.Count.EqualTo(1)),
            TimeSpan.FromSeconds(10));
    }

    /// <summary>The messages the API was sent.</summary>
    private static List<string> Sent(StubHandler handler) =>
        handler.Requests.Where(request => request.Url.EndsWith("/messages")).Select(request => request.Body!).ToList();

    /// <summary>
    /// The pick is asked about once, with the piece as the page's selection, and its chip stands on the site's widget,
    /// where the next message is typed.
    /// </summary>
    [Test]
    public void ThePlaceIsOutOfSight_APickItsWatchHears_IsAskedOnce_WithItsChipOnTheSitesWidget()
    {
        using var ctx = SharedContext(new GuideDoor(), out var handler, out var module);
        var (site, inPlace) = ScrolledPastThePlace(ctx, module, WidgetLayout.Corner);

        inPlace.InvokeAsync(() => inPlace.FindComponent<PieceWatch>().Instance.Pick("levels", "The levels"));
        WaitForTheAnswer(site);

        var sent = Sent(handler);
        Assert.Multiple(() =>
        {
            Assert.That(sent, Has.Count.EqualTo(1));
            Assert.That(sent[0], Does.Contain("\"selected\":{\"id\":\"levels\",\"heading\":\"The levels\"}"));
            Assert.That(site.Find(".piece-chip").TextContent, Does.Contain("The levels"));
        });
    }

    /// <summary>
    /// While the place is in view its widget answers, so a pick the site's watch hears is answered in the place and
    /// the site's widget stays the folded button.
    /// </summary>
    [Test]
    public void ThePlaceIsInView_APickTheSitesWatchHears_IsAnsweredInThePlace()
    {
        using var ctx = SharedContext(new GuideDoor(), out var handler, out var module);
        module.SetupVoid("watchPlace", _ => true).SetVoidResult();
        var site = Guide(ctx, WidgetLayout.Corner);
        var inPlace = Guide(ctx, WidgetLayout.InPlace);
        PlaceSeen(inPlace, module, inView: true);

        site.InvokeAsync(() => site.FindComponent<PieceWatch>().Instance.Pick("levels", "The levels"));
        WaitForTheAnswer(inPlace);

        Assert.Multiple(() =>
        {
            Assert.That(Sent(handler), Has.Count.EqualTo(1));
            Assert.That(site.FindAll(".widget-panel"), Is.Empty, "the site's panel stays shut");
            Assert.That(site.Find("button.widget-button").GetAttribute("aria-expanded"), Is.EqualTo("false"));
        });
    }
}
