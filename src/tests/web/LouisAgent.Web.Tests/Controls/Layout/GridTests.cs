using LouisAgent.Web.Controls.Layout;
using LouisAgent.Web.Controls.Lists;
using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Tests.Controls.Layout;

/// <summary>
/// Parts side by side in Bootstrap's grid, one under the other on a phone; and a list of links, each with its line.
/// </summary>
public class GridTests
{
    [Test]
    public void TheGrid_IsBootstrapsRow_AndEachCellACol()
    {
        using var ctx = new BunitContext();
        RenderFragment words = inner => inner.AddContent(0, "a");
        RenderFragment cells = builder =>
        {
            builder.OpenComponent<GridCell>(0);
            builder.AddComponentParameter(1, nameof(GridCell.ChildContent), words);
            builder.CloseComponent();
        };

        var cut = ctx.Render<Grid>(p => p.Add(grid => grid.Columns, 2).Add(grid => grid.ChildContent, cells));

        Assert.Multiple(() =>
        {
            Assert.That(cut.Find("div").ClassName, Is.EqualTo("row row-cols-1 row-cols-md-2 g-3 align-items-start"));
            Assert.That(cut.Find(".row > .col").TextContent, Is.EqualTo("a"));
        });
    }

    [Test]
    public void EachLink_GoesWhereItSays_WithItsLine()
    {
        using var ctx = new BunitContext();
        IReadOnlyList<LinkEntry> entries = [new("Uploads", "admin/imports", "Prices from a file.")];

        var cut = ctx.Render<LinkList>(p => p.Add(list => list.Entries, entries));

        Assert.Multiple(() =>
        {
            Assert.That(cut.Find(".link-list a").GetAttribute("href"), Is.EqualTo("admin/imports"));
            Assert.That(cut.Find(".link-list a").TextContent, Is.EqualTo("Uploads"));
            Assert.That(cut.Find(".link-list .muted").TextContent, Is.EqualTo("Prices from a file."));
        });
    }
}
