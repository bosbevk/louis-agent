using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Controls.Fields;

/// <summary>
/// One labelled choice, each value said in the words it is given: its label over it and a quiet line of help under
/// it, the choice Blazor's own <c>InputSelect</c>. An enum's members are its choices unless others are given, such
/// as the currencies a page knows.
/// </summary>
/// <remarks>
/// Adapter, as <see cref="NumberField"/> is: the label, the words and the look are ours, the select and its reading
/// Microsoft's. It takes any value, as <c>InputSelect</c> does, Louis's pick over a second control for a list of
/// strings and over every caller handing records of a value and its words. An enum's choices are every member, in
/// its order, so a new one shows with no page changed.
/// </remarks>
/// <typeparam name="TValue">What is chosen among: an enum, or any value with its choices given.</typeparam>
/// <seealso href="https://learn.microsoft.com/aspnet/core/blazor/forms/input-components">Blazor's input components</seealso>
public partial class ChoiceField<TValue>
{
    /// <summary>What the choice is for, shown over it.</summary>
    [Parameter, EditorRequired] public string Label { get; set; } = "";

    /// <summary>The value chosen.</summary>
    [Parameter] public TValue Value { get; set; } = default!;

    /// <summary>Told the value when another is chosen.</summary>
    [Parameter] public EventCallback<TValue> ValueChanged { get; set; }

    /// <summary>The values to choose among; an enum's members, in its order, when none are given.</summary>
    [Parameter] public IReadOnlyList<TValue>? Choices { get; set; }

    /// <summary>Each value in the words the reader sees.</summary>
    [Parameter, EditorRequired] public Func<TValue, string> Words { get; set; } = value => $"{value}";

    /// <summary>What the choice means, on a hover; none for none.</summary>
    [Parameter] public string? Title { get; set; }

    /// <summary>A line of help under the choice.</summary>
    [Parameter] public string? Hint { get; set; }

    /// <summary>Whether the choice can't be changed.</summary>
    [Parameter] public bool Disabled { get; set; }

    /// <summary>
    /// The values given, or every member of the enum, in its order; none for a value that is neither.
    /// </summary>
    private IEnumerable<TValue> Members =>
        Choices ?? (typeof(TValue).IsEnum ? Enum.GetValues(typeof(TValue)).Cast<TValue>() : []);

    /// <summary>Hands the chosen member back.</summary>
    private Task ChangedAsync(TValue chosen) => ValueChanged.InvokeAsync(chosen);
}
