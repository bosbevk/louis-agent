using LouisAgent.Web.Controls.Figures;
using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Tests.Controls;

/// <summary>
/// A small line of figures, such as what a chat cost so far: its words, or a site's own, with the whole detail on a
/// hover.
/// </summary>
public class FigureLineTests
{
    [Test]
    public void TheLine_SaysItsWords_WithItsDetailOnAHover()
    {
        using var ctx = new BunitContext();

        var cut = ctx.Render<FigureLine>(p => p
            .Add(line => line.Text, "This chat: R0.12").Add(line => line.Detail, "3 requests"));

        Assert.Multiple(() =>
        {
            Assert.That(cut.Find(".figure-line").TextContent, Is.EqualTo("This chat: R0.12"));
            Assert.That(cut.Find(".figure-line").GetAttribute("title"), Is.EqualTo("3 requests"));
        });
    }

    [Test]
    public void ASitesOwnWords_StandInstead()
    {
        using var ctx = new BunitContext();
        RenderFragment own = builder => builder.AddContent(0, "Ours");

        var cut = ctx.Render<FigureLine>(p => p
            .Add(line => line.Text, "This chat").Add(line => line.ChildContent, own));

        Assert.That(cut.Find(".figure-line").TextContent, Is.EqualTo("Ours"));
    }
}
