using LouisAgent.Web.Controls.Widget;
using LouisAgent.Web.Controls.Widget.Door;
using static LouisAgent.Web.Tests.Controls.Widget.Layouts.ChatWidgetInPlaceTests;

namespace LouisAgent.Web.Tests.Controls.Widget.Layouts;

/// <summary>
/// Back as a button: while the guide in place answers, the site's own widget is the corner's folded button, whatever
/// way the site placed it, so the guide is never twice on one screen. Let go, it stays that button until the visitor
/// opens it or the guide's own page move takes the place away, and only then is it a bar, a corner's panel or docked
/// again.
/// </summary>
public class ChatWidgetBackAsAButtonTests
{
    /// <summary>The site's widget and the guide in place, on one kept guide, with the place's watch answered.</summary>
    private static (IRenderedComponent<ChatWidget> Site, IRenderedComponent<ChatWidget> InPlace) TwoWidgets(
        BunitContext ctx, BunitJSModuleInterop module, WidgetLayout site)
    {
        module.SetupVoid("watchPlace", _ => true).SetVoidResult();
        return (Guide(ctx, site), Guide(ctx, WidgetLayout.InPlace));
    }

    /// <summary>
    /// The site's widget is the corner's folded button and nothing else: no bar, no panel, no docked place, and its
    /// button says it is shut.
    /// </summary>
    private static void AssertTheFoldedButton(IRenderedComponent<ChatWidget> site)
    {
        Assert.Multiple(() =>
        {
            Assert.That(site.FindAll(".agent-bar"), Is.Empty, "no bar");
            Assert.That(site.FindAll(".widget-panel"), Is.Empty, "no panel");
            Assert.That(site.Find(".chat-widget").ClassList,
                Has.None.AnyOf("is-bar", "is-docked", "is-open"), "no layout of its own");
            Assert.That(site.Find("button.widget-button").GetAttribute("aria-expanded"), Is.EqualTo("false"));
            Assert.That(site.Find("button.widget-button").ClassList, Has.No.Member("d-xl-none"), "the corner's");
        });
    }

    /// <summary>The guide in place takes over, and the site's widget folds to the corner's button, a bar too.</summary>
    [TestCase(WidgetLayout.Bar)]
    [TestCase(WidgetLayout.Corner)]
    [TestCase(WidgetLayout.Docked)]
    public void TheGuideInPlaceTakesOver_TheSitesWidget_IsTheCornersFoldedButton(WidgetLayout layout)
    {
        using var ctx = SharedContext(new GuideDoor(), out _, out var module);
        var (site, inPlace) = TwoWidgets(ctx, module, layout);

        PlaceSeen(inPlace, module, inView: true);

        site.WaitForAssertion(() => AssertTheFoldedButton(site));
    }

    /// <summary>
    /// A button's question while the guide in place answers opens nothing of the site's widget: the answer is the
    /// place's, and the site's widget stays the folded button.
    /// </summary>
    [TestCase(WidgetLayout.Bar)]
    [TestCase(WidgetLayout.Corner)]
    public void ADoorsQuestionWhileThePlaceAnswers_TheSitesPanelStaysShut(WidgetLayout layout)
    {
        var door = new GuideDoor();
        using var ctx = SharedContext(door, out _, out var module);
        var (site, inPlace) = TwoWidgets(ctx, module, layout);
        PlaceSeen(inPlace, module, inView: true);

        inPlace.InvokeAsync(() => door.Ask("Walk me through this site."));
        WaitForTheAnswer(inPlace);

        site.WaitForAssertion(() => AssertTheFoldedButton(site));
    }

    /// <summary>
    /// The visitor scrolls away from the place with nothing asked, and the site's widget answers again, still as the
    /// folded button.
    /// </summary>
    [TestCase(WidgetLayout.Bar)]
    [TestCase(WidgetLayout.Corner)]
    public void ThePlaceScrollsAway_TheSitesWidget_StaysTheFoldedButton(WidgetLayout layout)
    {
        using var ctx = SharedContext(new GuideDoor(), out _, out var module);
        var (site, inPlace) = TwoWidgets(ctx, module, layout);
        PlaceSeen(inPlace, module, inView: true);

        PlaceSeen(inPlace, module, inView: false);

        site.WaitForAssertion(() => AssertTheFoldedButton(site));
    }

    /// <summary>
    /// The guide in place answers by showing a place, and its own move takes it off the screen: the site's widget
    /// stands as the site placed it again, open, so the answer is in front of the visitor where the page went.
    /// </summary>
    [TestCase(WidgetLayout.Bar, ".agent-bar")]
    [TestCase(WidgetLayout.Corner, ".chat-widget.is-open .widget-panel")]
    public void TheGuidesOwnMoveTakesThePlaceAway_TheSitesWidgetOpens(WidgetLayout layout, string standing)
    {
        var door = new GuideDoor();
        using var ctx = SharedContext(door, out _, out var module);
        var (site, inPlace) = TwoWidgets(ctx, module, layout);
        PlaceSeen(inPlace, module, inView: true);
        inPlace.InvokeAsync(() => door.Ask("where are the levels?"));
        WaitForTheAnswer(inPlace);

        PlaceSeen(inPlace, module, inView: false);

        site.WaitForAssertion(() => Assert.That(site.FindAll(standing), Has.Count.EqualTo(1)));
    }

    /// <summary>
    /// Let go and then opened, the site's widget stands as the site placed it again: a bar as a bar, a corner as its
    /// open panel, docked in its place.
    /// </summary>
    [TestCase(WidgetLayout.Bar, ".agent-bar")]
    [TestCase(WidgetLayout.Corner, ".chat-widget.is-open .widget-panel")]
    [TestCase(WidgetLayout.Docked, ".chat-widget.is-docked .widget-panel.is-docked")]
    public void LetGoThenOpened_TheSitesWidgetStandsAsPlaced(WidgetLayout layout, string standing)
    {
        using var ctx = SharedContext(new GuideDoor(), out _, out var module);
        var (site, inPlace) = TwoWidgets(ctx, module, layout);
        PlaceSeen(inPlace, module, inView: true);
        PlaceSeen(inPlace, module, inView: false);

        site.WaitForElement("button.widget-button").Click();

        site.WaitForAssertion(() => Assert.That(site.FindAll(standing), Has.Count.EqualTo(1)));
    }

    /// <summary>
    /// Let go, the site's widget answers a button's question as the door always opened it, so the answer is never
    /// hidden behind the folded button.
    /// </summary>
    [Test]
    public void LetGo_ADoorsQuestion_OpensTheSitesBar()
    {
        var door = new GuideDoor();
        using var ctx = SharedContext(door, out _, out var module);
        var (site, inPlace) = TwoWidgets(ctx, module, WidgetLayout.Bar);
        PlaceSeen(inPlace, module, inView: true);
        PlaceSeen(inPlace, module, inView: false);

        site.InvokeAsync(() => door.Ask("where are the levels?"));

        site.WaitForAssertion(() => Assert.That(site.FindAll(".agent-bar"), Has.Count.EqualTo(1)),
            TimeSpan.FromSeconds(10));
    }
}
