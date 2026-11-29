using LouisAgent.Web.Chats;
using LouisAgent.Web.Controls.Widget;
using LouisAgent.Web.Controls.Widget.Door;
using LouisAgent.Web.Controls.Widget.Door.Answering;
using LouisAgent.Web.Scripts;
using LouisAgent.Web.Storage;
using LouisAgent.Web.Text;

namespace LouisAgent.Web.Tests.Controls.Widget.Door.Answering;

/// <summary>
/// F185.2 step 4, Louis's pick "In PlaceWatch's own test": the watch on a guide's place hands its widget the
/// answering while the place is in view and lets it go once it scrolls away, and only a widget in place asks the
/// browser to watch at all.
/// </summary>
public class PlaceWatchTests
{
    /// <summary>A browser for the runner's store and the widget's module, whose calls are recorded.</summary>
    private BunitContext _browser = default!;

    /// <summary>The widget's module in that browser, which records what it is asked.</summary>
    private BunitJSModuleInterop _module = default!;

    /// <summary>A fresh browser for each test, with the widget's module in it.</summary>
    [SetUp]
    public void StartBrowser()
    {
        _browser = new BunitContext();
        _browser.JSInterop.Mode = JSRuntimeMode.Loose;
        _module = _browser.JSInterop.SetupModule(FrameworkScripts.Widget);
    }

    /// <summary>The browser goes with the test.</summary>
    [TearDown]
    public void StopBrowser() => _browser.Dispose();

    /// <summary>A kept guide whose runner the first widget has built, as a widget does before it joins.</summary>
    private KeptGuide Kept()
    {
        var settings = new ChatSettings();
        var store = new ChatStore(_browser.JSInterop.JSRuntime, settings);
        var runner = new ChatRunner(FixtureApi.Client(settings), store, new ChatText(), () => Task.FromResult("s"));
        return new KeptGuide { Runner = runner };
    }

    /// <summary>One widget's place in line, hearing nothing the test needs.</summary>
    private static Answerer Joining(KeptGuide kept) => kept.Join(null, _ => { }, _ => { }, () => { });

    /// <summary>The widget's module, as the widget holds it.</summary>
    private JsModule Module() => new(_browser.JSInterop.JSRuntime, FrameworkScripts.Widget);

    /// <summary>The calls made to the widget's module by this name.</summary>
    private int Calls(string function) => _module.Invocations.Count(call => call.Identifier == function);

    /// <summary>
    /// The place comes into view, and its widget answers; it scrolls away, and the site's widget answers again.
    /// </summary>
    [Test]
    public void ThePlaceInView_ItsWidgetAnswers_AndAway_ItLetsGo()
    {
        var kept = Kept();
        var site = Joining(kept);
        var inPlace = Joining(kept);
        var watch = new PlaceWatch(inPlace, Module());

        watch.OnPlaceSeen(true);
        bool answersInView = inPlace.Answers;
        watch.OnPlaceSeen(false);

        Assert.Multiple(() =>
        {
            Assert.That(answersInView, Is.True);
            Assert.That(inPlace.Answers, Is.False);
            Assert.That(site.Answers, Is.True);
        });
    }

    /// <summary>
    /// A widget in place asks its module to watch once, however often it draws, and stops the watch when it goes; any
    /// other way to stand never watches, and has nothing to stop.
    /// </summary>
    [TestCase(WidgetLayout.InPlace, 1)]
    [TestCase(WidgetLayout.Corner, 0)]
    [TestCase(WidgetLayout.Bar, 0)]
    [TestCase(WidgetLayout.Docked, 0)]
    public async Task OnlyAWidgetInPlace_WatchesOnce_AndStopsWhenItGoes(WidgetLayout standing, int calls)
    {
        var watch = new PlaceWatch(Joining(Kept()), Module());

        await watch.WatchAsync(standing);
        await watch.WatchAsync(standing);
        await watch.DisposeAsync();

        Assert.Multiple(() =>
        {
            Assert.That(Calls("watchPlace"), Is.EqualTo(calls));
            Assert.That(Calls("unwatchPlace"), Is.EqualTo(calls));
        });
    }
}
