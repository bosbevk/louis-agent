using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Controls.Tables;

/// <summary>
/// One column of a <see cref="DataTable{TRow}"/>: its title, and what each row's cell shows, a text from the row or
/// controls made from it. It draws nothing itself; the table draws its head and its cells.
/// </summary>
/// <typeparam name="TRow">One row's data.</typeparam>
public partial class Column<TRow>
{
    /// <summary>The table the column belongs to.</summary>
    [CascadingParameter] public DataTable<TRow> Table { get; set; } = null!;

    /// <summary>The column's title, in its head.</summary>
    [Parameter] public string Title { get; set; } = "";

    /// <summary>The text a row's cell shows; or controls, through <see cref="ChildContent"/>.</summary>
    [Parameter] public Func<TRow, string?>? Value { get; set; }

    /// <summary>The controls a row's cell shows, made from the row.</summary>
    [Parameter] public RenderFragment<TRow>? ChildContent { get; set; }

    /// <summary>Whether the column holds numbers, set to the right so they line up.</summary>
    [Parameter] public bool Numeric { get; set; }

    /// <summary>Declares the column to its table.</summary>
    protected override void OnInitialized() => Table.Add(this);

    /// <summary>A row's cell: its controls, else its text.</summary>
    internal RenderFragment CellOf(TRow row) => ChildContent?.Invoke(row) ?? (builder =>
        builder.AddContent(0, Value?.Invoke(row)));
}
