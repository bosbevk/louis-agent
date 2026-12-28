using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Controls.Rows;

/// <summary>
/// A list of rows one under the next, for a parent that would otherwise put space between them, such as a card. It is
/// a templated component, so each row stands in a list item of its own.
/// </summary>
/// <typeparam name="TItem">What one row is drawn from.</typeparam>
public partial class RowList<TItem>
{
    /// <summary>What the rows are drawn from, in order.</summary>
    [Parameter, EditorRequired] public IReadOnlyList<TItem> Items { get; set; } = [];

    /// <summary>One row.</summary>
    [Parameter, EditorRequired] public required RenderFragment<TItem> ChildContent { get; set; }
}
