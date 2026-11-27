using LouisAgent.Web.Controls.Frames;
using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Tests.Controls.Frames;

/// <summary>
/// A part of a frame that scrolls on its own, such as a chat's messages: its names, which the frame's sheets style it
/// by, and what it holds.
/// </summary>
public class ScrollAreaTests
{
    [Test]
    public void TheArea_CarriesItsNames_AndHoldsItsContent()
    {
        using var ctx = new BunitContext();
        RenderFragment turns = builder => builder.AddContent(0, "turns");

        var cut = ctx.Render<ScrollArea>(p => p
            .Add(area => area.Name, "messages").Add(area => area.Also, "agent-list")
            .Add(area => area.ChildContent, turns));

        Assert.Multiple(() =>
        {
            Assert.That(cut.Find("div").ClassName, Is.EqualTo("messages agent-list"));
            Assert.That(cut.Find("div").TextContent, Is.EqualTo("turns"));
        });
    }
}
