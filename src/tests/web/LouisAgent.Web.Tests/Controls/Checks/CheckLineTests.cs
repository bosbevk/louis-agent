using LouisAgent.Web.Controls.Actions;
using LouisAgent.Web.Controls.Checks;

namespace LouisAgent.Web.Tests.Controls.Checks;

/// <summary>
/// A tick or a cross that says in words what it is, never a colour alone; and a checked line, its mark, its text and
/// why, set apart once a person changed it, with what follows under it.
/// </summary>
public class CheckLineTests
{
    [Test]
    public void AMark_SaysInWordsWhatItIs()
    {
        using var ctx = new BunitContext();

        var met = ctx.Render<CheckMark>(p => p.Add(mark => mark.Met, true).Add(mark => mark.Words, "met"));
        var missed = ctx.Render<CheckMark>(p => p.Add(mark => mark.Met, false).Add(mark => mark.Words, "not met"));

        Assert.Multiple(() =>
        {
            Assert.That(met.Find(".check-mark").ClassList, Does.Contain("is-met"));
            Assert.That(met.Find(".visually-hidden").TextContent, Is.EqualTo("met"));
            Assert.That(missed.Find(".check-mark").ClassList, Does.Contain("is-not-met"));
            Assert.That(missed.Find(".check-mark").TextContent, Is.EqualTo("✗"));
        });
    }

    [Test]
    public void ALine_ShowsItsMarkTextAndWhy_AndWhatFollows()
    {
        using var ctx = new BunitContext();

        var line = ctx.Render<CheckLine>(p => p
            .Add(check => check.Part, "mark-criterion").Add(check => check.Met, false)
            .Add(check => check.Words, "not met").Add(check => check.Text, "Says the price")
            .Add(check => check.WhyLead, "Flipped to not met.").Add(check => check.Why, "The judge said met.")
            .Add(check => check.Changed, true)
            .AddChildContent("<button>Undo</button>"));

        var root = line.Find("[data-part=mark-criterion]");
        Assert.Multiple(() =>
        {
            Assert.That(root.ClassList, Does.Contain("check-line").And.Contain("is-not-met").And.Contain("is-changed"));
            Assert.That(line.Find(".check-line-text").TextContent, Is.EqualTo("Says the price"));
            Assert.That(line.Find(".check-line-why").TextContent,
                Is.EqualTo("Flipped to not met. The judge said met."));
            Assert.That(line.Find(".check-line-body button").TextContent, Is.EqualTo("Undo"));
        });
    }

    [Test]
    public void ALineInCode_ShowsItsTextAsCode()
    {
        using var ctx = new BunitContext();

        var line = ctx.Render<CheckLine>(p => p
            .Add(check => check.Met, true).Add(check => check.Words, "met")
            .Add(check => check.Text, "ShowPage").Add(check => check.InCode, true));

        Assert.That(line.Find("code.check-line-text").TextContent, Is.EqualTo("ShowPage"));
    }

    [Test]
    public void APress_CanNameItsPart()
    {
        using var ctx = new BunitContext();

        var press = ctx.Render<ActionButton>(p =>
            p.Add(button => button.Text, "Flip").Add(button => button.Part, "flip"));

        Assert.That(press.Find("button").GetAttribute("data-part"), Is.EqualTo("flip"));
    }
}
