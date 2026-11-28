using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Controls.Switches;

/// <summary>
/// A few choices as pills beside their label, such as how many times to repeat a run: the chosen one pressed, for a
/// screen reader too, and a press hands its value back. For two or three values a person sees at once, where a
/// <c>ChoiceField</c>'s list would hide them.
/// </summary>
/// <typeparam name="TValue">What is chosen among.</typeparam>
public partial class ChoicePills<TValue>
{
    /// <summary>What the choice is, beside the pills and to a screen reader.</summary>
    [Parameter, EditorRequired] public string Label { get; set; } = "";

    /// <summary>The values, in the order they are offered.</summary>
    [Parameter, EditorRequired] public IReadOnlyList<TValue> Choices { get; set; } = [];

    /// <summary>The value chosen.</summary>
    [Parameter] public TValue Value { get; set; } = default!;

    /// <summary>Told the value a press chose.</summary>
    [Parameter] public EventCallback<TValue> ValueChanged { get; set; }

    /// <summary>Each value in the words the reader sees.</summary>
    [Parameter] public Func<TValue, string> Words { get; set; } = value => $"{value}";

    /// <summary>The page's name for the choice, so a page or a test can find it; none for none.</summary>
    [Parameter] public string? Part { get; set; }

    /// <summary>Whether a value is the one chosen.</summary>
    private bool IsChosen(TValue choice) => EqualityComparer<TValue>.Default.Equals(choice, Value);

    /// <summary>A pill's classes, the chosen one filled.</summary>
    private string ClassOf(TValue choice) => IsChosen(choice) ? "choice-pill is-chosen" : "choice-pill";

    /// <summary>A pill's pressed state, as a screen reader reads it.</summary>
    private string PressedOf(TValue choice) => IsChosen(choice) ? "true" : "false";
}
