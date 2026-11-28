using LouisAgent.Web.Controls.Tables;
using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Tests.Controls.Tables;

/// <summary>
/// A table of rows whose columns declare themselves: their titles in the head, each row's cells a text or controls,
/// numbers to the right, and a quiet line when there are no rows; in the admin's table look.
/// </summary>
public class DataTableTests
{
    /// <summary>One row of the test's table.</summary>
    private sealed record Fruit(string Name, int Count);

    /// <summary>The columns: a name, a count, and a cell made of other content.</summary>
    private static RenderFragment Columns => builder =>
    {
        builder.OpenComponent<Column<Fruit>>(0);
        builder.AddComponentParameter(1, nameof(Column<Fruit>.Title), "Name");
        builder.AddComponentParameter(2, nameof(Column<Fruit>.Value), (Func<Fruit, string?>)(fruit => fruit.Name));
        builder.CloseComponent();
        builder.OpenComponent<Column<Fruit>>(3);
        builder.AddComponentParameter(4, nameof(Column<Fruit>.Title), "Count");
        builder.AddComponentParameter(5, nameof(Column<Fruit>.Numeric), true);
        builder.AddComponentParameter(6, nameof(Column<Fruit>.ChildContent),
            (RenderFragment<Fruit>)(fruit => cell => cell.AddContent(0, $"{fruit.Count} kept")));
        builder.CloseComponent();
    };

    /// <summary>The columns' titles head the table, and each row's cells follow them.</summary>
    [Test]
    public void TheColumns_HeadTheTable_AndEachRowsCellsFollow()
    {
        using var ctx = new BunitContext();

        var table = ctx.Render<DataTable<Fruit>>(grid => grid.Add(t => t.Rows, [new Fruit("pear", 3)])
            .Add(t => t.ChildContent, Columns));

        Assert.Multiple(() =>
        {
            Assert.That(table.FindAll("th").Select(th => th.TextContent), Is.EqualTo(new[] { "Name", "Count" }));
            Assert.That(table.FindAll("td").Select(td => td.TextContent), Is.EqualTo(new[] { "pear", "3 kept" }));
            Assert.That(table.FindAll("td")[1].ClassList, Does.Contain("num"));
        });
        Snapshots.Match("Controls/DataTable.html", table.Markup);
    }

    /// <summary>With no rows, the table is a quiet line instead.</summary>
    [Test]
    public void NoRows_IsAQuietLine()
    {
        using var ctx = new BunitContext();

        var table = ctx.Render<DataTable<Fruit>>(grid => grid.Add(t => t.Rows, [])
            .Add(t => t.ChildContent, Columns).Add(t => t.Empty, "No fruit yet."));

        Assert.Multiple(() =>
        {
            Assert.That(table.FindAll("table"), Is.Empty);
            Assert.That(table.Find(".muted").TextContent, Is.EqualTo("No fruit yet."));
        });
    }
}
