using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Controls.Fields;

/// <summary>
/// One labelled box for a number, such as an amount: its label over it and a quiet line of help under it, the box
/// Blazor's own <c>InputNumber</c>, which reads what is typed and keeps none when it isn't a number.
/// </summary>
/// <remarks>
/// Adapter: the label, the hint and the look are ours, as every field's, and the box is Microsoft's, so reading a
/// number, empty and unparseable included, is the framework's own (Louis's pick, ADR 0125, over raw boxes of ours).
/// </remarks>
/// <seealso href="https://learn.microsoft.com/aspnet/core/blazor/forms/input-components">Blazor's input components</seealso>
public partial class NumberField
{
    /// <summary>What the box is for, shown over it.</summary>
    [Parameter, EditorRequired] public string Label { get; set; } = "";

    /// <summary>The number it holds; none for an empty box.</summary>
    [Parameter] public decimal? Value { get; set; }

    /// <summary>Told the number when it changes.</summary>
    [Parameter] public EventCallback<decimal?> ValueChanged { get; set; }

    /// <summary>The smallest step the arrows take, such as "0.01" for cents.</summary>
    [Parameter] public string Step { get; set; } = "any";

    /// <summary>The smallest number the box offers.</summary>
    [Parameter] public string? Min { get; set; }

    /// <summary>A line of help under the box.</summary>
    [Parameter] public string? Hint { get; set; }

    /// <summary>Whether the box can't be changed.</summary>
    [Parameter] public bool Disabled { get; set; }

    /// <summary>Hands the new number back.</summary>
    private Task ChangedAsync(decimal? number) => ValueChanged.InvokeAsync(number);
}
