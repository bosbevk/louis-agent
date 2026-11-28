using System.Globalization;
using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Controls.Layout;

/// <summary>
/// Parts of a page side by side, such as the admin's cards: so many across on a wide screen, one under the other on
/// a phone, each part a <see cref="GridCell"/>.
/// </summary>
/// <remarks>Bootstrap's grid, its row and columns, as every layout in the solution is (ADR 0085).</remarks>
/// <seealso href="https://getbootstrap.com/docs/5.3/layout/grid/#row-columns">Bootstrap 5.3: row columns</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0085-styles-are-written-in-sass.md">ADR 0085: styles are written in Sass</seealso>
public partial class Grid
{
    /// <summary>How many parts across on a wide screen.</summary>
    [Parameter] public int Columns { get; set; } = 2;

    /// <summary>How many parts across on the widest screens; the same as on a wide one when none is given.</summary>
    [Parameter] public int? Wide { get; set; }

    /// <summary>The cells.</summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }

    /// <summary>
    /// Bootstrap's classes: one across on a phone, the columns from its middle breakpoint up, and more from its
    /// extra-large one where asked.
    /// </summary>
    private string Classes =>
        $"row row-cols-1 row-cols-md-{Columns.ToString(CultureInfo.InvariantCulture)}{WideClass} g-3 align-items-start";

    /// <summary>The columns on the widest screens, where asked.</summary>
    private string WideClass => Wide is { } wide ? $" row-cols-xl-{wide.ToString(CultureInfo.InvariantCulture)}" : "";
}
