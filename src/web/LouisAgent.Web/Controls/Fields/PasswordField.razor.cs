using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Controls.Fields;

/// <summary>
/// A labelled password with a button to show it, so a person can see what they typed before they send it, and a
/// quiet line of help under it, such as the rules a new password must meet.
/// </summary>
/// <remarks>
/// A raw box of ours, as <see cref="TextField"/> is, since it hands back what is typed as it is typed and turns its
/// own type between hidden and shown, which Blazor's <c>InputText</c> doesn't. The words for the button are the
/// caller's, so an area says them in its own words.
/// </remarks>
public partial class PasswordField
{
    private bool _shown;

    /// <summary>What the box is for, shown over it.</summary>
    [Parameter, EditorRequired] public string Label { get; set; } = "";

    /// <summary>The password as typed.</summary>
    [Parameter] public string? Value { get; set; }

    /// <summary>Told the password on every keystroke.</summary>
    [Parameter] public EventCallback<string?> ValueChanged { get; set; }

    /// <summary>A line of help under the box.</summary>
    [Parameter] public string? Hint { get; set; }

    /// <summary>What the browser may fill in: <c>current-password</c> or <c>new-password</c>.</summary>
    [Parameter] public string Autocomplete { get; set; } = "current-password";

    /// <summary>What the button says to show the password.</summary>
    [Parameter] public string ShowText { get; set; } = "Show the password";

    /// <summary>What the button says to hide it again.</summary>
    [Parameter] public string HideText { get; set; } = "Hide the password";

    /// <summary>The box's type: shown as text, or hidden.</summary>
    private string InputType => _shown ? "text" : "password";

    /// <summary>What the button says now.</summary>
    private string ToggleText => _shown ? HideText : ShowText;

    /// <summary>A keystroke: handed back as typed.</summary>
    private Task TypedAsync(ChangeEventArgs typed) => ValueChanged.InvokeAsync(typed.Value?.ToString());

    /// <summary>Shows the password, or hides it again.</summary>
    private void Toggle() => _shown = !_shown;
}
