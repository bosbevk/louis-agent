using LouisAgent.Web.Controls.Actions;
using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Controls.Forms;

/// <summary>
/// The button that sends a <see cref="FormBox"/>, drawn as the theme's main press across the form's width.
/// </summary>
public partial class SubmitButton
{
    /// <summary>What the button says.</summary>
    [Parameter, EditorRequired] public string Text { get; set; } = "";

    /// <summary>Whether it can't be pressed now, such as while the form is being sent.</summary>
    [Parameter] public bool Disabled { get; set; }

    /// <summary>Which of the theme's buttons: the main press, the quiet one, or the danger one.</summary>
    [Parameter] public ButtonKind Kind { get; set; } = ButtonKind.Main;

    /// <summary>
    /// The button's classes for its kind; a third party's kind has no place on a form, so it is drawn as the main.
    /// </summary>
    private string Classes => Kind switch
    {
        ButtonKind.Quiet => "submit-button is-quiet",
        ButtonKind.Danger => "submit-button is-danger",
        _ => "submit-button"
    };
}
