using LouisAgent.Web.Chats;
using LouisAgent.Web.Controls.Widget.Door;
using LouisAgent.Web.Controls.Widget.Door.Answering;
using LouisAgent.Web.Storage;
using LouisAgent.Web.Text;

namespace LouisAgent.Web.Tests.Controls.Widget.Door.Answering;

/// <summary>
/// The guide's answer goes with the visitor. When the guide's own page move takes the widget that answers out of
/// sight, the fold it put on the guide is let go and the guide opens, once for that answer. A widget the visitor
/// scrolls away from, with no move of the guide's, leaves the guide folded as before.
/// </summary>
public class AnswererCarriedOffTests
{
    /// <summary>A browser for the runner's store, whose calls go nowhere.</summary>
    private BunitContext _browser = default!;

    /// <summary>A fresh browser for each test.</summary>
    [SetUp]
    public void StartBrowser()
    {
        _browser = new BunitContext();
        _browser.JSInterop.Mode = JSRuntimeMode.Loose;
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

    /// <summary>The guide's call that shows a place on the site.</summary>
    private static Block PageMove => new()
    {
        Kind = BlockKind.Tool,
        ToolName = ShowPageCall.Tool,
        ToolInput = """{"path":"/identities/levels"}"""
    };

    /// <summary>The guide gives one more answer, which shows a place or shows none.</summary>
    private static void Answer(KeptGuide kept, bool showsAPlace)
    {
        var answer = new Turn { Blocks = showsAPlace ? [PageMove] : [] };
        kept.Runner!.Chat ??= new Chat { SessionId = "s" };
        kept.Runner.Chat.Turns.Add(answer);
    }

    /// <summary>The site's widget and one in place on one guide, the one in place seen and answering.</summary>
    private (KeptGuide Kept, Answerer InPlace) TheGuideInPlaceAnswering()
    {
        var kept = Kept();
        Joining(kept);
        var inPlace = Joining(kept);
        inPlace.Take();
        return (kept, inPlace);
    }

    /// <summary>
    /// The answer shows a place and the widget that gave it scrolls out of sight: the guide is no longer folded, and
    /// its panel is open.
    /// </summary>
    [Test]
    public void TheAnswerShowsAPlace_ItsWidgetScrollsAway_TheGuideOpens()
    {
        var (kept, inPlace) = TheGuideInPlaceAnswering();
        Answer(kept, showsAPlace: true);

        inPlace.LetGo();

        Assert.That((kept.Folded, kept.Open), Is.EqualTo((false, true)));
    }

    /// <summary>An answer that shows nothing moved no page, so scrolling away leaves the guide folded.</summary>
    [Test]
    public void TheAnswerShowsNothing_ItsWidgetScrollsAway_TheGuideStaysFolded()
    {
        var (kept, inPlace) = TheGuideInPlaceAnswering();
        Answer(kept, showsAPlace: false);

        inPlace.LetGo();

        Assert.That((kept.Folded, kept.Open), Is.EqualTo((true, false)));
    }

    /// <summary>
    /// One answer opens the guide once. Back at the widget in place, the guide folds again, and scrolling away with
    /// no new answer is the visitor's own move, so it stays folded.
    /// </summary>
    [Test]
    public void OneAnswer_OpensTheGuideOnce()
    {
        var (kept, inPlace) = TheGuideInPlaceAnswering();
        Answer(kept, showsAPlace: true);
        inPlace.LetGo();

        inPlace.Take();
        inPlace.LetGo();

        Assert.That((kept.Folded, kept.Open), Is.EqualTo((true, false)));
    }

    /// <summary>
    /// The answer shows a place on another page, and the widget in place goes with its page: the guide opens on the
    /// page the visitor was taken to.
    /// </summary>
    [Test]
    public void TheAnswerShowsAnotherPage_ItsWidgetGoes_TheGuideOpens()
    {
        var (kept, inPlace) = TheGuideInPlaceAnswering();
        Answer(kept, showsAPlace: true);

        inPlace.Dispose();

        Assert.That((kept.Folded, kept.Open), Is.EqualTo((false, true)));
    }

    /// <summary>A widget that only waited was not the one that answered, so its going opens nothing.</summary>
    [Test]
    public void AWidgetThatOnlyWaited_ScrollsAway_TheGuideStaysFolded()
    {
        var kept = Kept();
        Joining(kept);
        var answering = Joining(kept);
        var waiting = Joining(kept);
        waiting.Take();
        answering.Take();
        Answer(kept, showsAPlace: true);

        waiting.LetGo();

        Assert.That((kept.Folded, kept.Open), Is.EqualTo((true, false)));
    }
}
