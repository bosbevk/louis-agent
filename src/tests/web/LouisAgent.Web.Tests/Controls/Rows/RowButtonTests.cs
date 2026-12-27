using LouisAgent.Web.Controls.Rows;
using LouisAgent.Web.Testing;

namespace LouisAgent.Web.Tests.Controls.Rows;

/// <summary>A list row that does one thing when pressed, with both lines in its accessible name.</summary>
public class RowButtonTests
{
    /// <summary>The whole row is one button and one press calls its action once.</summary>
    [Test]
    public void APress_CallsTheActionOnce()
    {
        using var ctx = new BunitContext();
        int calls = 0;
        var row = ctx.Render<RowButton>(p => p.Add(x => x.Heading, "Open draft")
            .Add(x => x.OnClick, () => calls++));

        var button = row.Find("button");
        button.Click();

        Assert.Multiple(() =>
        {
            Assert.That(row.FindAll("button"), Has.Count.EqualTo(1));
            Assert.That(button.GetAttribute("type"), Is.EqualTo("button"));
            Assert.That(button.TextContent.Trim(), Is.EqualTo("Open draft"));
            Assert.That(calls, Is.EqualTo(1));
        });
    }

    /// <summary>A disabled row takes no action even if a click reaches it.</summary>
    [Test]
    public void ADisabledRow_DoesNothing()
    {
        using var ctx = new BunitContext();
        int calls = 0;
        var row = ctx.Render<RowButton>(p => p.Add(x => x.Heading, "Open draft")
            .Add(x => x.Disabled, true).Add(x => x.OnClick, () => calls++));

        var button = row.Find("button");
        button.Click();

        Assert.Multiple(() =>
        {
            Assert.That(button.HasAttribute("disabled"), Is.True);
            Assert.That(calls, Is.Zero);
        });
    }

    /// <summary>The named row shows its end figure and gives a screen reader both lines in order.</summary>
    [Test]
    public void BothLines_NameTheButton_AndTheRowMatchesItsGoldenFile()
    {
        using var ctx = new BunitContext();
        var row = ctx.Render<RowButton>(p => p.Add(x => x.Heading, "Open draft")
            .Add(x => x.SecondLine, "Meeting notes").Add(x => x.End, "<b>3</b>").Add(x => x.Part, "draft"));

        var button = row.Find("button[data-part=draft]");
        Assert.Multiple(() =>
        {
            Assert.That(button.GetAttribute("aria-label"), Is.EqualTo("Open draft Meeting notes"));
            Assert.That(row.Find(".row-link-heading").TextContent, Is.EqualTo("Open draft"));
            Assert.That(row.Find(".row-link-body").TextContent, Does.Contain("Meeting notes"));
            Assert.That(row.Find(".row-link-end").TextContent, Is.EqualTo("3"));
        });
        Snapshots.Match("Controls/Rows/RowButton.html", row.Markup);
    }
}
