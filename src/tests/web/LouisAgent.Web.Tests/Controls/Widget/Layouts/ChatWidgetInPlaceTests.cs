using System.Net;
using System.Reflection;
using System.Text;
using LouisAgent.Web.Api;
using LouisAgent.Web.Chats;
using LouisAgent.Web.Components.Areas;
using LouisAgent.Web.Controls.Site.Addresses;
using LouisAgent.Web.Controls.Widget;
using LouisAgent.Web.Controls.Widget.Door;
using LouisAgent.Web.Scripts;
using LouisAgent.Web.Storage;
using LouisAgent.Web.Text;
using LouisAgent.Web.Usage;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;

namespace LouisAgent.Web.Tests.Controls.Widget.Layouts;

/// <summary>
/// The in-place layout (F185.2 step 2, Louis's pick "A fourth layout, InPlace"): the widget as the open panel in the
/// box its page gave it, always there, with no round button, no minimise or maximise and no close, since there is
/// nothing to fold it to.
/// </summary>
public class ChatWidgetInPlaceTests
{
    /// <summary>A context with what the widget asks for, over the stub API.</summary>
    private static BunitContext Context()
    {
        var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        var settings = new ChatSettings();
        var api = FixtureApi.Client(settings, out _);
        ctx.Services.AddSingleton(settings);
        ctx.Services.AddSingleton(api);
        ctx.Services.AddSingleton(new CurrencyState(api, ctx.JSInterop.JSRuntime));
        ctx.Services.AddSingleton(new ChatText());
        return ctx;
    }

    /// <summary>The widget, in place, with the framework's guide's words.</summary>
    private static IRenderedComponent<ChatWidget> InPlace(BunitContext ctx) =>
        ctx.Render<ChatWidget>(parameters => parameters
            .Add(widget => widget.Title, "Ask the guide")
            .Add(widget => widget.Greeting, "Ask me anything about this framework.")
            .Add(widget => widget.Placeholder, "Your question…")
            .Add(widget => widget.Layout, WidgetLayout.InPlace));

    /// <summary>In place, it is the open panel at once, with no button of any kind to fold or size it.</summary>
    [Test]
    public void InPlace_ItIsTheOpenPanel_WithNoRoundButtonAndNoWindowButtons()
    {
        using var ctx = Context();

        var cut = InPlace(ctx);

        Assert.Multiple(() =>
        {
            Assert.That(cut.Find(".chat-widget").ClassList, Is.SupersetOf(new[] { "is-in-place", "is-open" }));
            Assert.That(cut.Find(".widget-panel").ClassList, Does.Contain("is-in-place"));
            Assert.That(cut.FindAll("button.widget-button"), Is.Empty);
            Assert.That(cut.FindAll(".window-tool"), Is.Empty);
            Assert.That(cut.FindAll(".widget-close"), Is.Empty);
            Assert.That(cut.FindAll("#composer-input"), Has.Count.EqualTo(1));
        });
    }

    /// <summary>The in-place widget's markup, pinned to a golden file.</summary>
    [Test]
    public void InPlace_ItsMarkupIsPinned() =>
        Snapshots.Match("Controls/Widget/Layouts/ChatWidget.in-place.html", InPlace(Context()).Markup);

    /// <summary>
    /// A site that keeps its guide, with a door for buttons to ask through and its addresses, whose API answers every
    /// message with the guide's ShowPage turn, and the widget's module, which hears every place shown.
    /// </summary>
    internal static BunitContext SharedContext(GuideDoor door, out StubHandler handler, out BunitJSModuleInterop module)
    {
        var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        var settings = new ChatSettings();
        var stub = new StubHandler(request => request.RequestUri!.AbsolutePath.EndsWith("/messages")
            ? new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(ChatWidgetTests.ShowPageStream, Encoding.UTF8, "text/event-stream")
            }
            : FixtureApi.Answer(request));
        handler = stub;
        var api = new AgentApi(new HttpClient(stub) { BaseAddress = new Uri("http://localhost/") }, settings);
        ctx.Services.AddSingleton(settings);
        ctx.Services.AddSingleton(api);
        ctx.Services.AddSingleton(new CurrencyState(api, ctx.JSInterop.JSRuntime));
        ctx.Services.AddSingleton(new ChatText());
        ctx.Services.AddSingleton(new SiteAddresses("home", ["/", "/identities"]));
        ctx.Services.AddSingleton(door);
        // A site with no area named, the showroom left out: the guide is kept by every site, so its two widgets share
        // one talk all the same (Louis's pick "B").
        ctx.Services.AddSiteAreas(_ => { });

        module = ctx.JSInterop.SetupModule(FrameworkScripts.Widget);
        module.Setup<Page>("pageText").SetResult(new Page("/", "louis-agent", "An AI agent framework.", []));
        module.SetupVoid("showArea", _ => true);
        return ctx;
    }

    /// <summary>One widget of the guide, standing as it is told.</summary>
    internal static IRenderedComponent<ChatWidget> Guide(BunitContext ctx, WidgetLayout layout) =>
        ctx.Render<ChatWidget>(parameters => parameters
            .Add(widget => widget.Identity, "guide")
            .Add(widget => widget.Layout, layout));

    /// <summary>The messages the API was sent.</summary>
    private static List<string> MessagesSent(StubHandler handler) =>
        handler.Requests.Where(request => request.Url.EndsWith("/messages")).Select(request => request.Body!).ToList();

    /// <summary>Waits until the guide's answer is drawn in the widget and it can be asked again.</summary>
    internal static void WaitForTheAnswer(IRenderedComponent<ChatWidget> cut) =>
        cut.WaitForState(() => cut.FindAll(".turn").Count > 0 && cut.FindAll("button.send").Count == 1,
            TimeSpan.FromSeconds(10));

    /// <summary>
    /// F185.2: the site's widget and one in place share one talk, and a button's question at the door goes once,
    /// answered by the widget built first, as a lone widget always has.
    /// </summary>
    [TestCase(WidgetLayout.Corner)]
    [TestCase(WidgetLayout.Bar)]
    public void TwoWidgetsOfOneGuide_ADoorsQuestion_GoesOnce(WidgetLayout site)
    {
        var door = new GuideDoor();
        using var ctx = SharedContext(door, out var handler, out _);
        Guide(ctx, site);
        var inPlace = Guide(ctx, WidgetLayout.InPlace);

        inPlace.InvokeAsync(() => door.Ask("Walk me through this site."));

        WaitForTheAnswer(inPlace);
        Assert.That(MessagesSent(handler), Has.Count.EqualTo(1));
    }

    /// <summary>
    /// F185.2: a ShowPage call in the shared talk moves the page once, by the widget that answers, whichever widget
    /// the visitor typed in.
    /// </summary>
    [Test]
    public void TwoWidgetsOfOneGuide_TheGuidesPageMove_IsMadeOnce()
    {
        using var ctx = SharedContext(new GuideDoor(), out _, out var module);
        Guide(ctx, WidgetLayout.Corner);
        var inPlace = Guide(ctx, WidgetLayout.InPlace);

        inPlace.Find("#composer-input").Input("where are the levels?");
        inPlace.Find("button.send").Click();

        WaitForTheAnswer(inPlace);
        Assert.That(module.Invocations.Where(call => call.Identifier == "showArea").ToList(), Has.Count.EqualTo(1));
    }

    /// <summary>
    /// The renderer disposes a widget its page no longer draws; bUnit's own Dispose leaves the component be, so the
    /// test does what the renderer would.
    /// </summary>
    private static void Gone(IRenderedComponent<ChatWidget> widget) =>
        widget.InvokeAsync(() => widget.Instance.DisposeAsync().AsTask()).Wait();

    /// <summary>
    /// F185.2: the answering widget goes, and the other one answers a door's question, once; the one gone neither
    /// sends it nor moves the page.
    /// </summary>
    [Test]
    public void TheAnsweringWidgetGoes_TheOtherAnswers_TheDoorAndTheMove_Once()
    {
        var door = new GuideDoor();
        using var ctx = SharedContext(door, out var handler, out var module);
        var site = Guide(ctx, WidgetLayout.Corner);
        var inPlace = Guide(ctx, WidgetLayout.InPlace);

        Gone(site);
        inPlace.InvokeAsync(() => door.Ask("where are the levels?"));

        WaitForTheAnswer(inPlace);
        Assert.Multiple(() =>
        {
            Assert.That(MessagesSent(handler), Has.Count.EqualTo(1));
            Assert.That(module.Invocations.Where(call => call.Identifier == "showArea").ToList(),
                Has.Count.EqualTo(1));
        });
    }

    /// <summary>
    /// F185.2, a page change beside the guide in place: the site's widget of the next layout is built before the old
    /// one goes. The old one going leaves the newer one answering and listening, so a door's question goes once.
    /// </summary>
    [Test]
    public void ASitesWidgetReplaced_TheNewerAnswers_ADoorsQuestionGoesOnce()
    {
        var door = new GuideDoor();
        using var ctx = SharedContext(door, out var handler, out var module);
        var before = Guide(ctx, WidgetLayout.Bar);
        var inPlace = Guide(ctx, WidgetLayout.InPlace);
        var after = Guide(ctx, WidgetLayout.Corner);

        Gone(before);
        after.InvokeAsync(() => door.Ask("where are the levels?"));

        WaitForTheAnswer(inPlace);
        Assert.Multiple(() =>
        {
            Assert.That(MessagesSent(handler), Has.Count.EqualTo(1));
            Assert.That(module.Invocations.Where(call => call.Identifier == "showArea").ToList(),
                Has.Count.EqualTo(1));
        });
    }

    /// <summary>The calls the widget made to its module to watch its place.</summary>
    private static List<JSRuntimeInvocation> Watches(BunitJSModuleInterop module) =>
        module.Invocations.Where(call => call.Identifier == "watchPlace").ToList();

    /// <summary>
    /// F185.2 step 4: only the widget in place has a place to watch, so only it asks its module to watch; the corner,
    /// the bar and docked never do.
    /// </summary>
    [TestCase(WidgetLayout.InPlace, 1)]
    [TestCase(WidgetLayout.Corner, 0)]
    [TestCase(WidgetLayout.Bar, 0)]
    [TestCase(WidgetLayout.Docked, 0)]
    public void OnlyTheWidgetInPlace_WatchesItsPlace(WidgetLayout layout, int watches)
    {
        using var ctx = SharedContext(new GuideDoor(), out _, out var module);
        module.SetupVoid("watchPlace", _ => true);

        Guide(ctx, layout);

        Assert.That(Watches(module), Has.Count.EqualTo(watches));
    }

    /// <summary>
    /// Tells the widget its place came into view or scrolled away, as the module does: through the reference it was
    /// handed to watch with, by the name the module calls.
    /// </summary>
    internal static void PlaceSeen(IRenderedComponent<ChatWidget> widget, BunitJSModuleInterop module, bool inView)
    {
        object reference = Watches(module).Single().Arguments[0]!;
        object target = reference.GetType().GetProperty("Value")!.GetValue(reference)!;
        var callback = target.GetType().GetMethods()
            .Single(method => method.GetCustomAttribute<JSInvokableAttribute>() is { } invokable
                              && (invokable.Identifier ?? method.Name) == "OnPlaceSeen");
        widget.InvokeAsync(() => callback.Invoke(target, [inView])).Wait();
    }

    /// <summary>
    /// F185.2 step 4: the place comes into view, and the widget in place answers; a button's question goes once. It
    /// scrolls away, and the site's widget answers again; the next question goes once too.
    /// </summary>
    [Test]
    public void ThePlaceInViewThenAway_ADoorsQuestionGoesOnceEachTime()
    {
        var door = new GuideDoor();
        using var ctx = SharedContext(door, out var handler, out var module);
        module.SetupVoid("watchPlace", _ => true);
        var site = Guide(ctx, WidgetLayout.Corner);
        var inPlace = Guide(ctx, WidgetLayout.InPlace);

        PlaceSeen(inPlace, module, inView: true);
        inPlace.InvokeAsync(() => door.Ask("Walk me through this site."));
        WaitForTheAnswer(inPlace);
        int inView = MessagesSent(handler).Count;

        PlaceSeen(inPlace, module, inView: false);
        site.InvokeAsync(() => door.Ask("where are the levels?"));
        site.WaitForState(() => MessagesSent(handler).Count >= 2 && site.FindAll("button.send").Count == 1,
            TimeSpan.FromSeconds(10));

        Assert.Multiple(() =>
        {
            Assert.That(inView, Is.EqualTo(1));
            Assert.That(MessagesSent(handler), Has.Count.EqualTo(2));
        });
    }

    /// <summary>The widget's module, its line ends folded.</summary>
    private static string WidgetModule => File.ReadAllText(Path.Combine(TestPaths.RepoRoot,
        "src/web/LouisAgent.Web/Controls/Widget/ChatWidget.razor.js")).ReplaceLineEndings("\n");

    /// <summary>
    /// F185.2 step 4: the module watches the place with the browser's own IntersectionObserver, tells the widget by
    /// the name it listens on, and lets the observer go when the widget stops watching.
    /// </summary>
    [Test]
    public void TheModule_WatchesThePlaceWithAnIntersectionObserver_AndLetsItGo()
    {
        Assert.Multiple(() =>
        {
            Assert.That(WidgetModule, Does.Contain("export function watchPlace("));
            Assert.That(WidgetModule, Does.Contain("new IntersectionObserver("));
            Assert.That(WidgetModule, Does.Contain("invokeMethodAsync(\"OnPlaceSeen\""));
            Assert.That(WidgetModule, Does.Contain("export function unwatchPlace("));
            Assert.That(WidgetModule, Does.Contain(".disconnect()"));
        });
    }
}
