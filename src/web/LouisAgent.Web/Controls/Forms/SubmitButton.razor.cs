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
}
