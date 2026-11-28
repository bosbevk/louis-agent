using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Controls.Compose;

/// <summary>
/// A question to tap, such as the first one an empty chat offers: a short lead, such as Tap to ask, over the question
/// itself, and a press asks it.
/// </summary>
public partial class PromptButton
{
    /// <summary>The short lead over the question.</summary>
    [Parameter, EditorRequired] public string Lead { get; set; } = "";

    /// <summary>The question.</summary>
    [Parameter, EditorRequired] public string Text { get; set; } = "";

    /// <summary>Told when the question is tapped.</summary>
    [Parameter] public EventCallback OnClick { get; set; }
}
