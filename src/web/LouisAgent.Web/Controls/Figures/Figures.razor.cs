using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Controls.Figures;

/// <summary>A row of figures side by side, each a <see cref="Figure"/>: a big value over its small name.</summary>
/// <remarks>
/// The figures' look was three copies in three components; it is the theme's figures, drawn here once.
/// </remarks>
public partial class Figures
{
    /// <summary>The figures, each a <see cref="Figure"/>.</summary>
    [Parameter, EditorRequired] public RenderFragment ChildContent { get; set; } = null!;
}
