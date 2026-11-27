using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Controls.Fields;

/// <summary>
/// One labelled tick: a box and the words beside it, the box Blazor's own <c>InputCheckbox</c>.
/// </summary>
/// <remarks>Adapter, as the other fields are: the words and the look ours, the box Microsoft's.</remarks>
/// <seealso href="https://learn.microsoft.com/aspnet/core/blazor/forms/input-components">Blazor's input components</seealso>
public partial class CheckField
{
    /// <summary>What ticking it means, beside the box.</summary>
    [Parameter, EditorRequired] public string Label { get; set; } = "";

    /// <summary>Whether it is ticked.</summary>
    [Parameter] public bool Value { get; set; }

    /// <summary>Told when it is ticked or not.</summary>
    [Parameter] public EventCallback<bool> ValueChanged { get; set; }

    /// <summary>Whether it can't be changed.</summary>
    [Parameter] public bool Disabled { get; set; }

    /// <summary>Hands the tick back.</summary>
    private Task ChangedAsync(bool ticked) => ValueChanged.InvokeAsync(ticked);
}
