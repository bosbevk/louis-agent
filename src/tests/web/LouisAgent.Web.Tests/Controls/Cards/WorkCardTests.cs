using LouisAgent.Web.Controls.Cards;
using LouisAgent.Web.Controls.Trails;
using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Tests.Controls.Cards;

/// <summary>
/// A piece of work on a card: who does it, under a small label, with their picture; where it stands, live while it
/// runs; and what the page puts under that head.
/// </summary>
public class WorkCardTests
{
    [TestCase(TrailState.Waiting, "work-item running")]
    [TestCase(TrailState.Failed, "work-item failed")]
    [TestCase(TrailState.Done, "work-item")]
    public void TheCard_SaysWhoAndWhereItStands(TrailState state, string classes)
    {
        using var ctx = new BunitContext();
        RenderFragment body = builder => builder.AddContent(0, "steps");

        var cut = ctx.Render<WorkCard>(p => p
            .Add(card => card.Label, "Handed to").Add(card => card.Who, "Researcher").Add(card => card.Picture, "a.svg")
            .Add(card => card.State, state).Add(card => card.StateText, "Working")
            .Add(card => card.ChildContent, body));

        Assert.Multiple(() =>
        {
            Assert.That(cut.Find("section").ClassName, Is.EqualTo(classes));
            Assert.That(cut.Find(".work-who small").TextContent, Is.EqualTo("Handed to"));
            Assert.That(cut.Find(".work-who strong").TextContent, Is.EqualTo("Researcher"));
            Assert.That(cut.Find("img.work-avatar").GetAttribute("src"), Is.EqualTo("a.svg"));
            Assert.That(cut.Find(".work-status").TextContent, Is.EqualTo("Working"));
            Assert.That(cut.Find("section").TextContent, Does.EndWith("steps"));
        });
    }
}
