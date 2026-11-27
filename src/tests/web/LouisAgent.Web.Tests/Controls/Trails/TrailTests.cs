using LouisAgent.Web.Controls.Trails;
using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Tests.Controls.Trails;

/// <summary>
/// Steps as they happen, such as a subagent's tool calls: each step's sign for its state, its name and what it was
/// given, a trail nested inside a step for the work handed on.
/// </summary>
public class TrailTests
{
    [TestCase(TrailState.Waiting, "⋯")]
    [TestCase(TrailState.Failed, "✗")]
    [TestCase(TrailState.Done, "✓")]
    public void EachState_HasItsSign(TrailState state, string sign) =>
        Assert.That(TrailMarks.Of(state), Is.EqualTo(sign));

    [Test]
    public void AStep_IsItsSign_ItsName_AndWhatItWasGiven()
    {
        using var ctx = new BunitContext();

        var cut = ctx.Render<TrailStep>(p => p
            .Add(step => step.State, TrailState.Failed).Add(step => step.Name, "read_page")
            .Add(step => step.Detail, "https://x.test"));

        Assert.Multiple(() =>
        {
            Assert.That(cut.Find("li").ClassName, Is.EqualTo("trail-step is-failed"));
            Assert.That(cut.Find(".trail-mark").TextContent, Is.EqualTo("✗"));
            Assert.That(cut.Find(".trail-name").TextContent, Is.EqualTo("read_page"));
            Assert.That(cut.Find(".trail-detail").TextContent, Is.EqualTo("https://x.test"));
        });
    }

    [Test]
    public void AStepThatHandedWorkOn_KeepsItsName_AndHoldsItsBodyUnder()
    {
        using var ctx = new BunitContext();
        RenderFragment body = builder => builder.AddContent(0, "their trail");

        var cut = ctx.Render<TrailStep>(p => p
            .Add(step => step.Name, "Lookup").Add(step => step.Detail, "web-reader")
            .Add(step => step.ChildContent, body));

        Assert.Multiple(() =>
        {
            Assert.That(cut.Find("li").ClassList, Does.Contain("has-body"));
            Assert.That(cut.Find(".trail-body .trail-name").TextContent, Is.EqualTo("Lookup"));
            Assert.That(cut.Find(".trail-body").TextContent, Does.EndWith("their trail"));
        });
    }

    [Test]
    public void AQuietLine_ShowsItsWholeOnAHover()
    {
        using var ctx = new BunitContext();

        var cut = ctx.Render<LouisAgent.Web.Controls.Text.QuietLine>(p => p
            .Add(line => line.Text, "Find the price…").Add(line => line.Title, "Find the price of bread"));

        Assert.That(cut.Find(".muted").GetAttribute("title"), Is.EqualTo("Find the price of bread"));
    }

    [Test]
    public void ANestedTrail_SitsInsideItsStep()
    {
        using var ctx = new BunitContext();
        RenderFragment steps = builder => builder.AddContent(0, "inner");

        var cut = ctx.Render<Trail>(p => p.Add(trail => trail.Nested, true).Add(trail => trail.ChildContent, steps));

        Assert.That(cut.Find("ol").ClassName, Is.EqualTo("trail nested"));
    }
}
