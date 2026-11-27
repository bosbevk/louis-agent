using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Controls.Fields;

/// <summary>
/// One labelled choice among an enum's members, each said in the words it is given: its label over it and a quiet
/// line of help under it, the choice Blazor's own <c>InputSelect</c>.
/// </summary>
/// <remarks>
/// Adapter, as <see cref="NumberField"/> is: the label, the words and the look are ours, the select and its reading
/// Microsoft's. The options are every member of the enum, in its order, so a new choice shows with no page changed.
/// </remarks>
/// <typeparam name="TValue">The enum chosen among.</typeparam>
/// <seealso href="https://learn.microsoft.com/aspnet/core/blazor/forms/input-components">Blazor's input components</seealso>
public partial class ChoiceField<TValue> where TValue : struct, Enum
{
    /// <summary>What the choice is for, shown over it.</summary>
    [Parameter, EditorRequired] public string Label { get; set; } = "";

    /// <summary>The member chosen.</summary>
    [Parameter] public TValue Value { get; set; }

    /// <summary>Told the member when another is chosen.</summary>
    [Parameter] public EventCallback<TValue> ValueChanged { get; set; }

    /// <summary>Each member in the words the reader sees.</summary>
    [Parameter, EditorRequired] public Func<TValue, string> Words { get; set; } = member => member.ToString();

    /// <summary>A line of help under the choice.</summary>
    [Parameter] public string? Hint { get; set; }

    /// <summary>Whether the choice can't be changed.</summary>
    [Parameter] public bool Disabled { get; set; }

    /// <summary>Every member of the enum, in its order.</summary>
    private static TValue[] Members => Enum.GetValues<TValue>();

    /// <summary>Hands the chosen member back.</summary>
    private Task ChangedAsync(TValue chosen) => ValueChanged.InvokeAsync(chosen);
}
