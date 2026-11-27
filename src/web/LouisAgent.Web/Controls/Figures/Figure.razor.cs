using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Controls.Figures;

/// <summary>One figure among <see cref="Figures"/>: a big value over its small name.</summary>
public partial class Figure
{
    /// <summary>The value, as it is shown: a count, an amount, a share.</summary>
    [Parameter, EditorRequired] public string Value { get; set; } = "";

    /// <summary>What the value is, under it.</summary>
    [Parameter, EditorRequired] public string Name { get; set; } = "";
}
