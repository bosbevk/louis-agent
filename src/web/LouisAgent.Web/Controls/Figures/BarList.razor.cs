using System.Globalization;
using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Controls.Figures;

/// <summary>
/// Counts set side by side as bars: each item's name, a bar as long as its share of the largest, in the one accent
/// colour, and its count. The admin's overview splits the month's talks this way.
/// </summary>
public partial class BarList
{
    /// <summary>The whole of a bar, its share as a percent.</summary>
    private const decimal Whole = 100m;

    /// <summary>The bars, in the order shown.</summary>
    [Parameter, EditorRequired] public IReadOnlyList<BarItem> Items { get; set; } = [];

    /// <summary>A bar's length, as a share of the largest, written for the style.</summary>
    private string ShareOf(BarItem item) => item.Count == 0
        ? "0"
        : (Whole * item.Count / Math.Max(1, Items.Max(other => other.Count))).ToString("0",
            CultureInfo.InvariantCulture);
}
