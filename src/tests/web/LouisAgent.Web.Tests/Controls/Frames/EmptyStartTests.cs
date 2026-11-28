using LouisAgent.Web.Controls.Frames;

namespace LouisAgent.Web.Tests.Controls.Frames;

/// <summary>
/// The start of an empty page or chat: its title, a few lines that type out one after another, a hint, and the
/// message box under them, in a landmark of its own where the page has none.
/// </summary>
public class EmptyStartTests
{
    [Test]
    public void TheStart_TypesItsLinesInTurn_AndHoldsTheBoxUnderThem()
    {
        using var ctx = new BunitContext();

        var start = ctx.Render<EmptyStart>(p => p
            .Add(view => view.Title, "LOUIS AGENT").Add(view => view.Lines, ["MEMORY CHECK OK", "READY."])
            .Add(view => view.Hint, "<span>Ask about your code.</span>")
            .Add(view => view.Composer, "<textarea></textarea>"));

        var lines = start.FindAll(".boot p");
        Assert.Multiple(() =>
        {
            Assert.That(start.Find("div.empty h1").TextContent, Is.EqualTo("LOUIS AGENT"));
            Assert.That(start.Find("div.empty").HasAttribute("role"), Is.False);
            Assert.That(lines.Select(line => line.GetAttribute("style")), Is.EqualTo(new[] { "--i:0", "--i:1" }));
            Assert.That(lines[1].QuerySelector(".cursor"), Is.Not.Null);
            Assert.That(start.Find(".hint").TextContent, Is.EqualTo("Ask about your code."));
            Assert.That(start.Find(".composer.composer-centred textarea"), Is.Not.Null);
        });
    }

    [Test]
    public void AStartOfItsOwn_IsThePagesMain_WithNoLinesOrBox()
    {
        using var ctx = new BunitContext();

        var start = ctx.Render<EmptyStart>(p => p
            .Add(view => view.Title, "Nothing here").Add(view => view.Main, true).Add(view => view.Class, "start-page")
            .Add(view => view.Hint, "<a href=\"./\">Back</a>"));

        Assert.Multiple(() =>
        {
            Assert.That(start.Find("div.empty.start-page[role=main] h1").TextContent, Is.EqualTo("Nothing here"));
            Assert.That(start.FindAll(".boot"), Is.Empty);
            Assert.That(start.FindAll(".composer"), Is.Empty);
        });
    }
}
