using LouisAgent.Web.Controls.Rows;
using LouisAgent.Web.Testing;

namespace LouisAgent.Web.Tests.Controls.Rows;

/// <summary>A list row that does one thing when pressed, named by what it holds.</summary>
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

    /// <summary>
    /// The button takes its name from what it holds, so a screen reader hears the two lines and what stands at the
    /// end. A label of its own would hide all of them.
    /// </summary>
    [Test]
    public void TheName_IsAllTheButtonHolds()
    {
        using var ctx = new BunitContext();
        var row = ctx.Render<RowButton>(p => p.Add(x => x.Heading, "Open draft")
            .Add(x => x.SecondLine, "Meeting notes").Add(x => x.End, "<b>3</b>"));

        var button = row.Find("button");
        Assert.Multiple(() =>
        {
            Assert.That(button.HasAttribute("aria-label"), Is.False);
            Assert.That(button.HasAttribute("aria-labelledby"), Is.False);
            Assert.That(row.Find(".row-link-end").HasAttribute("aria-hidden"), Is.False);
        });
    }

    /// <summary>A long name gives way to what stands at the end, so a count or a word is not broken up.</summary>
    [Test]
    public void WhatStandsAtTheEnd_KeepsItsPlace()
    {
        using var ctx = new BunitContext();
        var row = ctx.Render<RowButton>(p => p.Add(x => x.Heading, "Open draft").Add(x => x.End, "<b>3</b>"));

        var end = row.Find(".row-link-end");

        // A box of its own that centres what it holds, so an arrow stands level with the row's middle.
        Assert.That(end.ClassList, Is.SupersetOf(new[] { "flex-shrink-0", "d-flex", "align-items-center" }));
    }

    /// <summary>A named row shows its two lines and its end figure.</summary>
    [Test]
    public void ANamedRow_MatchesItsGoldenFile()
    {
        using var ctx = new BunitContext();
        var row = ctx.Render<RowButton>(p => p.Add(x => x.Heading, "Open draft")
            .Add(x => x.SecondLine, "Meeting notes").Add(x => x.End, "<b>3</b>").Add(x => x.Part, "draft"));

        Assert.Multiple(() =>
        {
            Assert.That(row.Find(".row-link-heading").TextContent, Is.EqualTo("Open draft"));
            Assert.That(row.Find(".row-link-body").TextContent, Does.Contain("Meeting notes"));
            Assert.That(row.Find(".row-link-end").TextContent, Is.EqualTo("3"));
        });
        Snapshots.Match("Controls/Rows/RowButton.html", row.Markup);
    }
}
