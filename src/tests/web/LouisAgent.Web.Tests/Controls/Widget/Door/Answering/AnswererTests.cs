using LouisAgent.Web.Api;
using LouisAgent.Web.Chats;
using LouisAgent.Web.Controls.Widget.Door;
using LouisAgent.Web.Controls.Widget.Door.Answering;
using LouisAgent.Web.Storage;
using LouisAgent.Web.Text;

namespace LouisAgent.Web.Tests.Controls.Widget.Door.Answering;

/// <summary>
/// F185.2, Louis's pick "A": the widgets of one guide each hold their own place in line, and only the one that
/// answers hears the door's questions, so a question goes once however many widgets draw the guide.
/// </summary>
public class AnswererTests
{
    /// <summary>Stands in for one widget: what it heard from the door, and how often it was told to redraw.</summary>
    private sealed class Widget
    {
        /// <summary>The questions the door handed this widget.</summary>
        public List<string?> Heard { get; } = [];

        /// <summary>How often it was told another widget answers now.</summary>
        public int Redrawn { get; private set; }

        /// <summary>Its place in line, from the kept guide.</summary>
        public Answerer Place { get; private set; } = default!;

        /// <summary>The widget comes to the guide, as a widget does when it is built.</summary>
        public static Widget Joining(KeptGuide kept, GuideDoor door)
        {
            var widget = new Widget();
            widget.Place = kept.Join(door, widget.Heard.Add, _ => { }, () => widget.Redrawn++);
            return widget;
        }
    }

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

    /// <summary>The first widget answers, as a lone widget always has, and a door's question reaches only it.</summary>
    [Test]
    public void TwoWidgets_TheFirstAnswers_AndADoorsQuestionReachesOnlyIt()
    {
        var door = new GuideDoor();
        var kept = Kept();
        var site = Widget.Joining(kept, door);
        var inPlace = Widget.Joining(kept, door);

        door.Ask("Walk me through this site.");

        Assert.Multiple(() =>
        {
            Assert.That(site.Place.Answers, Is.True);
            Assert.That(inPlace.Place.Answers, Is.False);
            Assert.That(site.Heard, Is.EqualTo(new[] { "Walk me through this site." }));
            Assert.That(inPlace.Heard, Is.Empty);
        });
    }

    /// <summary>
    /// A question one widget heard from the page goes to the widget that answers, whichever of them heard it.
    /// </summary>
    [Test]
    public void AQuestionAWaitingWidgetHeard_GoesToTheOneThatAnswers()
    {
        var door = new GuideDoor();
        var kept = Kept();
        var site = Widget.Joining(kept, door);
        var inPlace = Widget.Joining(kept, door);

        inPlace.Place.Ask("Tell me about the levels.");
        site.Place.Ask("And the modes?");

        Assert.Multiple(() =>
        {
            Assert.That(site.Heard, Is.EqualTo(new[] { "Tell me about the levels.", "And the modes?" }));
            Assert.That(inPlace.Heard, Is.Empty);
        });
    }

    /// <summary>The piece the visitor selected is the guide's, so every widget is told to draw again with it.</summary>
    [Test]
    public void APieceIsSelected_EveryWidgetIsToldToDrawAgain()
    {
        var door = new GuideDoor();
        var kept = Kept();
        var site = Widget.Joining(kept, door);
        var inPlace = Widget.Joining(kept, door);
        var levels = new PageArea("levels", "The levels");

        kept.Piece = levels;

        Assert.Multiple(() =>
        {
            Assert.That(kept.Piece, Is.EqualTo(levels));
            Assert.That((site.Redrawn, inPlace.Redrawn), Is.EqualTo((1, 1)));
        });
    }

    /// <summary>A widget that takes over hears the door alone, and both widgets are told to draw again once.</summary>
    [Test]
    public void AWidgetTakesOver_ItAloneHearsTheDoor_AndBothAreToldOnce()
    {
        var door = new GuideDoor();
        var kept = Kept();
        var site = Widget.Joining(kept, door);
        var inPlace = Widget.Joining(kept, door);

        inPlace.Place.Take();
        door.Open();

        Assert.Multiple(() =>
        {
            Assert.That(inPlace.Heard, Is.EqualTo(new string?[] { null }));
            Assert.That(site.Heard, Is.Empty);
            Assert.That((site.Redrawn, inPlace.Redrawn), Is.EqualTo((1, 1)));
        });
    }

    /// <summary>The widget that took over lets go, and the one that answered before it answers again.</summary>
    [Test]
    public void TheWidgetThatTookOverLetsGo_TheOneBeforeItAnswersAgain()
    {
        var door = new GuideDoor();
        var kept = Kept();
        var site = Widget.Joining(kept, door);
        var inPlace = Widget.Joining(kept, door);
        inPlace.Place.Take();

        inPlace.Place.LetGo();
        door.Ask("And the prices?");

        Assert.Multiple(() =>
        {
            Assert.That(site.Place.Answers, Is.True);
            Assert.That(site.Heard, Is.EqualTo(new[] { "And the prices?" }));
            Assert.That(inPlace.Heard, Is.Empty);
        });
    }

    /// <summary>
    /// The answering widget goes: the other one answers, and the one gone hears nothing more, not the door and not
    /// that another answers.
    /// </summary>
    [Test]
    public void TheAnsweringWidgetGoes_TheOtherAnswers_AndTheOneGoneHearsNothing()
    {
        var door = new GuideDoor();
        var kept = Kept();
        var site = Widget.Joining(kept, door);
        var inPlace = Widget.Joining(kept, door);

        site.Place.Dispose();
        inPlace.Place.Take();
        inPlace.Place.LetGo();
        door.Ask("Still there?");

        Assert.Multiple(() =>
        {
            Assert.That(inPlace.Place.Answers, Is.True);
            Assert.That(inPlace.Heard, Is.EqualTo(new[] { "Still there?" }));
            Assert.That(site.Heard, Is.Empty);
            Assert.That(site.Redrawn, Is.Zero, "a widget gone is told nothing");
        });
    }

    /// <summary>
    /// A page change: the site's widget of the next layout comes before the old one goes. The old one going leaves
    /// the newer one answering, never the widget in place, and the newer one still hears the door.
    /// </summary>
    [Test]
    public void AWidgetReplaced_TheNewerOneAnswers_AndTheOldOneGoingNeverLetsItGo()
    {
        var door = new GuideDoor();
        var kept = Kept();
        var before = Widget.Joining(kept, door);
        var inPlace = Widget.Joining(kept, door);
        var after = Widget.Joining(kept, door);

        before.Place.Dispose();
        before.Place.Dispose();
        door.Ask("Where was I?");

        Assert.Multiple(() =>
        {
            Assert.That(after.Place.Answers, Is.True);
            Assert.That(after.Heard, Is.EqualTo(new[] { "Where was I?" }));
            Assert.That(inPlace.Heard, Is.Empty);
            Assert.That(before.Heard, Is.Empty);
        });
    }

    /// <summary>
    /// The widget in place answers when the site's widget is replaced: it keeps answering, and when it lets go the
    /// newer site widget answers.
    /// </summary>
    [Test]
    public void AWidgetReplacedWhileAnotherAnswers_ThatOneKeepsAnswering_ThenHandsToTheNewer()
    {
        var door = new GuideDoor();
        var kept = Kept();
        var before = Widget.Joining(kept, door);
        var inPlace = Widget.Joining(kept, door);
        inPlace.Place.Take();
        var after = Widget.Joining(kept, door);

        before.Place.Dispose();
        bool stillInPlace = inPlace.Place.Answers;
        inPlace.Place.LetGo();

        Assert.Multiple(() =>
        {
            Assert.That(stillInPlace, Is.True);
            Assert.That(after.Place.Answers, Is.True);
        });
    }

    /// <summary>
    /// F185.2 step 5: a widget takes over, and the guide is folded, its panel shut whatever the door opened; let go,
    /// it stays folded; only an opening lets the fold go, and the widgets are told each time.
    /// </summary>
    [Test]
    public void AWidgetTakesOver_TheGuideStaysFolded_UntilItIsOpened()
    {
        var door = new GuideDoor();
        var kept = Kept();
        var site = Widget.Joining(kept, door);
        var inPlace = Widget.Joining(kept, door);
        kept.Open = true;

        inPlace.Place.Take();
        var taken = (kept.Folded, kept.Open);
        inPlace.Place.LetGo();
        var letGo = (kept.Folded, kept.Open);
        int redrawn = site.Redrawn;
        kept.Open = true;

        Assert.Multiple(() =>
        {
            Assert.That(taken, Is.EqualTo((true, false)), "taken over");
            Assert.That(letGo, Is.EqualTo((true, false)), "let go");
            Assert.That((kept.Folded, kept.Open), Is.EqualTo((false, true)), "opened");
            Assert.That(site.Redrawn, Is.EqualTo(redrawn + 1), "told the fold is let go");
        });
    }

    /// <summary>
    /// A widget gone can't take the answering back, nor step back in line: a late call from its place's watch
    /// changes nothing, and the widget answering keeps the door.
    /// </summary>
    [Test]
    public void AWidgetGone_ItsPlaceTakesOrLetsGo_NothingChanges()
    {
        var door = new GuideDoor();
        var kept = Kept();
        var site = Widget.Joining(kept, door);
        var inPlace = Widget.Joining(kept, door);

        inPlace.Place.Dispose();
        inPlace.Place.Take();
        inPlace.Place.LetGo();
        door.Ask("Who answers?");

        Assert.Multiple(() =>
        {
            Assert.That(site.Place.Answers, Is.True);
            Assert.That(site.Heard, Is.EqualTo(new[] { "Who answers?" }));
            Assert.That(kept.Folded, Is.False, "a gone widget folds nothing");
        });
    }

    /// <summary>
    /// FX280, two places on one page: A takes over, then B; A scrolls away while B answers, then B does. Neither is in
    /// view, so the site's widget answers, never A.
    /// </summary>
    [Test]
    public void TwoPlaces_TheEarlierScrollsAwayFirst_TheSitesWidgetAnswers()
    {
        var door = new GuideDoor();
        var kept = Kept();
        var site = Widget.Joining(kept, door);
        var first = Widget.Joining(kept, door);
        var second = Widget.Joining(kept, door);

        first.Place.Take();
        second.Place.Take();
        first.Place.LetGo();
        second.Place.LetGo();

        Assert.Multiple(() =>
        {
            Assert.That(site.Place.Answers, Is.True, "no place is in view");
            Assert.That(first.Place.Answers, Is.False, "the place that scrolled away first");
        });
    }

    /// <summary>
    /// FX280: A takes over, then B; B scrolls away while A is still in view, so A answers again, not the site's widget.
    /// </summary>
    [Test]
    public void TwoPlaces_TheLaterScrollsAway_TheEarlierStillInViewAnswers()
    {
        var door = new GuideDoor();
        var kept = Kept();
        var site = Widget.Joining(kept, door);
        var first = Widget.Joining(kept, door);
        var second = Widget.Joining(kept, door);

        first.Place.Take();
        second.Place.Take();
        second.Place.LetGo();

        Assert.Multiple(() =>
        {
            Assert.That(first.Place.Answers, Is.True, "still in view");
            Assert.That(site.Place.Answers, Is.False);
        });
    }

    /// <summary>
    /// FX280: A answers in view; B joins below the fold, so its watch lets go at once; then A scrolls away. Neither is
    /// in view, so the site's widget answers, never B.
    /// </summary>
    [Test]
    public void APlaceJoinsOutOfView_TheAnsweringScrollsAway_TheSitesWidgetAnswers()
    {
        var door = new GuideDoor();
        var kept = Kept();
        var site = Widget.Joining(kept, door);
        var first = Widget.Joining(kept, door);
        first.Place.Take();
        var second = Widget.Joining(kept, door);

        second.Place.LetGo();
        first.Place.LetGo();

        Assert.Multiple(() =>
        {
            Assert.That(site.Place.Answers, Is.True, "no place is in view");
            Assert.That(second.Place.Answers, Is.False, "joined out of view and never came into it");
        });
    }

    /// <summary>A widget that waits lets go or goes, and the one answering is not disturbed.</summary>
    [Test]
    public void AWaitingWidgetLetsGo_TheOneAnsweringIsNotDisturbed()
    {
        var door = new GuideDoor();
        var kept = Kept();
        var site = Widget.Joining(kept, door);
        var inPlace = Widget.Joining(kept, door);

        inPlace.Place.LetGo();
        inPlace.Place.Dispose();

        Assert.Multiple(() =>
        {
            Assert.That(site.Place.Answers, Is.True);
            Assert.That(site.Redrawn, Is.Zero);
        });
    }
}
