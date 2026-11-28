using LouisAgent.Web.Controls.Rows;

namespace LouisAgent.Web.Tests.Controls.Rows;

/// <summary>
/// A row of a list that is all one link: what comes first, its lines, and a figure at its end, the open one marked
/// for a screen reader too; and a few words in a tone, as a line, a pill or a figure.
/// </summary>
public class RowLinkTests
{
    [Test]
    public void ARow_IsOneLink_WithItsStartLinesAndEnd()
    {
        using var ctx = new BunitContext();

        var row = ctx.Render<RowLink>(p => p
            .Add(link => link.Href, "admin/evals/guide").Add(link => link.Part, "conversation-row")
            .Add(link => link.Start, "<i>✓</i>").Add(link => link.End, "<b>3 of 3</b>")
            .AddChildContent("<span>guide-walk</span>"));

        var link = row.Find("a[data-part=conversation-row]");
        Assert.Multiple(() =>
        {
            Assert.That(link.GetAttribute("href"), Is.EqualTo("admin/evals/guide"));
            Assert.That(link.HasAttribute("aria-current"), Is.False);
            Assert.That(link.QuerySelector(".row-link-body")!.TextContent, Is.EqualTo("guide-walk"));
            Assert.That(link.QuerySelector(".row-link-end")!.TextContent, Is.EqualTo("3 of 3"));
            Assert.That(link.FirstElementChild!.TextContent, Is.EqualTo("✓"));
        });
    }

    [Test]
    public void ARow_LeadsWithItsHeading_AndWhatStandsBesideIt()
    {
        using var ctx = new BunitContext();

        var row = ctx.Render<RowLink>(p => p
            .Add(link => link.Href, "x").Add(link => link.Heading, "guide-walk")
            .Add(link => link.Beside, "<em>now passes</em>"));

        Assert.That(row.Find(".row-link-body > .row-link-heading").TextContent, Is.EqualTo("guide-walknow passes"));
    }

    [Test]
    public void TheOpenRow_IsMarked()
    {
        using var ctx = new BunitContext();

        var row = ctx.Render<RowLink>(p => p.Add(link => link.Href, "x").Add(link => link.Current, true));

        Assert.Multiple(() =>
        {
            Assert.That(row.Find("a").ClassList, Does.Contain("is-current"));
            Assert.That(row.Find("a").GetAttribute("aria-current"), Is.EqualTo("page"));
        });
    }

    [Test]
    public void Words_CanStandAsAParagraphOfTheirOwn()
    {
        using var ctx = new BunitContext();

        var line = ctx.Render<ToneText>(p =>
            p.Add(text => text.Text, "The run was stopped.").Add(text => text.Line, true));

        Assert.That(line.Find("p.tone-text").TextContent, Is.EqualTo("The run was stopped."));
    }

    [Test]
    public void Words_TakeTheirTone_AsAPillOrAFigure()
    {
        using var ctx = new BunitContext();

        var pill = ctx.Render<ToneText>(p => p
            .Add(text => text.Text, "now passes").Add(text => text.Tone, Tone.Good).Add(text => text.Pill, true));
        var figure = ctx.Render<ToneText>(p => p
            .Add(text => text.Text, "1 of 3").Add(text => text.Tone, Tone.Danger).Add(text => text.Figure, true)
            .Add(text => text.Part, "repeats"));

        Assert.Multiple(() =>
        {
            Assert.That(pill.Find(".tone-text").ClassList, Does.Contain("is-good").And.Contain("is-pill"));
            Assert.That(figure.Find("[data-part=repeats]").ClassList,
                Does.Contain("is-danger").And.Contain("is-figure"));
            Assert.That(figure.Find(".tone-text").TextContent, Is.EqualTo("1 of 3"));
        });
    }

    /// <summary>Words that tell a change, such as Saved, say they are a status, so a screen reader reads them out.</summary>
    [Test]
    public void AStatus_IsReadOut_AndOtherWordsAreNot()
    {
        using var ctx = new BunitContext();

        var status = ctx.Render<ToneText>(p => p.Add(text => text.Text, "Saved").Add(text => text.Status, true));
        var plain = ctx.Render<ToneText>(p => p.Add(text => text.Text, "Saved"));

        Assert.Multiple(() =>
        {
            Assert.That(status.Find(".tone-text").GetAttribute("role"), Is.EqualTo("status"));
            Assert.That(plain.Find(".tone-text").HasAttribute("role"), Is.False);
        });
    }
}
