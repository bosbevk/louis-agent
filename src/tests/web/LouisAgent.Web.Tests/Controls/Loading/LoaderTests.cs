using LouisAgent.Choices;
using LouisAgent.Web.Controls.Loading;

namespace LouisAgent.Web.Tests.Controls.Loading;

/// <summary>
/// The loader a page shows while it waits: the page's words, out of sight, for a screen reader to read where they
/// stand, and the outline of what is coming, which only the eye sees, drawn in the shape the page names.
/// </summary>
public class LoaderTests
{
    /// <summary>The words a page gives the loader while it waits.</summary>
    private const string Words = "Fetching the latest work.";

    /// <summary>The loader in the given shape, saying the words.</summary>
    private static IRenderedComponent<Loader> Loader(BunitContext ctx, LoaderShape shape) =>
        ctx.Render<Loader>(parameters => parameters
            .Add(loader => loader.Words, Words)
            .Add(loader => loader.Shape, shape));

    /// <summary>
    /// Whatever its shape, the loader holds the page's words once, out of sight, and an outline a screen reader
    /// skips. It is no live region: its words are there from the first paint, and a live region speaks only of what
    /// changes after that.
    /// </summary>
    [TestCaseSource(nameof(Shapes))]
    public void ItHoldsItsWordsOnce_OutOfSight_AndItsOutlineHidden(LoaderShape shape)
    {
        using var ctx = new BunitContext();

        var cut = Loader(ctx, shape);

        Assert.Multiple(() =>
        {
            Assert.That(cut.FindAll("[role]"), Is.Empty);
            Assert.That(cut.FindAll(".visually-hidden"), Has.Count.EqualTo(1));
            Assert.That(cut.Find(".loader > .visually-hidden").TextContent, Is.EqualTo(Words));
            Assert.That(cut.Find(".loader-outline").GetAttribute("aria-hidden"), Is.EqualTo("true"));
            Assert.That(cut.Find(".loader").GetAttribute("data-shape"), Is.EqualTo(shape.Wire()));
        });
    }

    /// <summary>Each column stacks its pieces with a gap between them, through Bootstrap's own classes.</summary>
    [TestCaseSource(nameof(Shapes))]
    public void EachColumn_StacksItsPieces_WithBootstrapsClasses(LoaderShape shape)
    {
        using var ctx = new BunitContext();

        var cut = Loader(ctx, shape);

        var columns = cut.FindAll(".loader-outline > div");
        Assert.That(columns, Is.Not.Empty);
        Assert.That(columns, Has.All.Matches<AngleSharp.Dom.IElement>(column =>
            column.ClassList.Contains("d-flex")
            && column.ClassList.Contains("flex-column")
            && column.ClassList.Contains("gap-3")));
    }

    /// <summary>Lines are a heading bar and lines of words, with no window.</summary>
    [Test]
    public void Lines_DrawBarsAndNoWindow()
    {
        using var ctx = new BunitContext();

        var cut = Loader(ctx, LoaderShape.Lines);

        Assert.Multiple(() =>
        {
            Assert.That(cut.FindAll(".loader-window"), Is.Empty);
            Assert.That(cut.FindAll(".loader-bar.is-heading"), Has.Count.EqualTo(1));
            Assert.That(cut.FindAll(".loader-bar:not(.is-heading)"), Has.Count.GreaterThan(1));
        });
    }

    /// <summary>A window is a heading bar over one card's outline.</summary>
    [Test]
    public void AWindow_IsAHeadingOverOneCard()
    {
        using var ctx = new BunitContext();

        var cut = Loader(ctx, LoaderShape.Window);

        Assert.Multiple(() =>
        {
            Assert.That(cut.FindAll(".loader-window"), Has.Count.EqualTo(1));
            Assert.That(cut.FindAll(".loader-bar"), Has.Count.EqualTo(1));
        });
    }

    /// <summary>
    /// A board is a window beside lines, in Bootstrap's two columns that stack on a phone, as the now board lays out
    /// its busy work beside what shipped.
    /// </summary>
    [Test]
    public void ABoard_IsAWindowBesideLines_InTwoColumns()
    {
        using var ctx = new BunitContext();

        var cut = Loader(ctx, LoaderShape.Board);

        Assert.Multiple(() =>
        {
            Assert.That(cut.FindAll(".loader-outline > .col-12.col-lg-6"), Has.Count.EqualTo(2));
            Assert.That(cut.FindAll(".loader-window"), Has.Count.EqualTo(1));
            Assert.That(cut.FindAll(".loader-bar.is-heading"), Has.Count.EqualTo(2));
        });
    }

    /// <summary>Each shape's markup is pinned, so a change to how it draws is seen in its diff.</summary>
    [TestCaseSource(nameof(Shapes))]
    public void EachShape_MatchesItsGolden(LoaderShape shape)
    {
        using var ctx = new BunitContext();

        Snapshots.Match($"Controls/Loading/Loader-{shape.Wire()}.html", Loader(ctx, shape).Markup);
    }

    /// <summary>Every shape a page can name.</summary>
    private static IEnumerable<LoaderShape> Shapes() => Enum.GetValues<LoaderShape>();
}
