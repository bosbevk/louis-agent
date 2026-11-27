using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Controls.Tables;

/// <summary>
/// Rows of one kind in a table, each column named by a <see cref="Column{TRow}"/> inside it, and a quiet line when
/// there are none. The admin's table look, from the theme, wherever it stands.
/// </summary>
/// <remarks>
/// Composite, as Blazor's QuickGrid builds a grid: the columns declare themselves inside the table, each with its
/// title and what its cell shows, and the table draws the head and the rows. So a page says what its columns are and
/// never writes a row or a cell (ADR 0125). Louis's pick: a control of our own, over QuickGrid, a package, and over a
/// table in each area.
/// </remarks>
/// <typeparam name="TRow">One row's data.</typeparam>
/// <seealso href="https://learn.microsoft.com/aspnet/core/blazor/components/quickgrid">QuickGrid, the pattern</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0125-a-site-is-configured-framework-components.md">ADR 0125: every page is configured framework components</seealso>
public partial class DataTable<TRow>
{
    private readonly List<Column<TRow>> _columns = [];

    /// <summary>The rows, in the order shown.</summary>
    [Parameter, EditorRequired] public IReadOnlyList<TRow> Rows { get; set; } = [];

    /// <summary>The columns, each a <see cref="Column{TRow}"/>.</summary>
    [Parameter, EditorRequired] public RenderFragment ChildContent { get; set; } = null!;

    /// <summary>What a row is known by, so a row keeps its place as rows change; its position when not given.</summary>
    [Parameter] public Func<TRow, object>? Key { get; set; }

    /// <summary>The quiet line when there are no rows.</summary>
    [Parameter] public string Empty { get; set; } = "";

    /// <summary>The columns declared so far, in their order.</summary>
    internal IReadOnlyList<Column<TRow>> Columns => _columns;

    /// <summary>A column declares itself, once, as it is first drawn.</summary>
    internal void Add(Column<TRow> column)
    {
        if (_columns.Contains(column)) return;
        _columns.Add(column);
        StateHasChanged();
    }

    /// <summary>What a row is known by.</summary>
    private object KeyOf(TRow row, int place) => Key?.Invoke(row) ?? place;
}
