using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Controls.Actions.Buttons;

/// <summary>
/// A button drawn as one of the theme's buttons, as <see cref="LinkButton"/> draws a link, for a press that stays on
/// the page, such as Save as PDF: a site gives its words, its kind and what a press does.
/// </summary>
public partial class PressButton
{
    /// <summary>What the button does, in its words.</summary>
    [Parameter, EditorRequired] public string Text { get; set; } = "";

    /// <summary>Which of the theme's buttons it is drawn as.</summary>
    [Parameter] public ButtonKind Kind { get; set; }

    /// <summary>Its part's name, by which a test or a page's styles find it; none for none.</summary>
    [Parameter] public string? Part { get; set; }

    /// <summary>Told when the button is pressed.</summary>
    [Parameter] public EventCallback OnClick { get; set; }
}
