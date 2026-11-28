using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

namespace LouisAgent.Web.Controls.Inputs;

/// <summary>
/// A bare box set into a line, where a thing's name is changed in place: it hands back each keystroke, each key the
/// person presses, so the page can keep on Enter and give up on Escape, and when they leave it.
/// </summary>
/// <remarks>
/// A raw box of ours, as the text field is, since Blazor's <c>InputText</c> hands back nothing until the person
/// leaves it and nothing of the keys pressed.
/// </remarks>
public partial class RenameBox
{
    /// <summary>The box's id on the page, so a script can put the cursor in it when it opens.</summary>
    [Parameter] public string? Id { get; set; }

    /// <summary>What the box is for, said to a screen reader, since it stands without a label.</summary>
    [Parameter, EditorRequired] public string Label { get; set; } = "";

    /// <summary>The name as typed so far.</summary>
    [Parameter] public string Value { get; set; } = "";

    /// <summary>Told the name on every keystroke.</summary>
    [Parameter] public EventCallback<string> ValueChanged { get; set; }

    /// <summary>Told each key the person presses.</summary>
    [Parameter] public EventCallback<KeyboardEventArgs> OnKeyDown { get; set; }

    /// <summary>Told when the person leaves the box.</summary>
    [Parameter] public EventCallback OnLeave { get; set; }

    /// <summary>A keystroke: handed back as typed.</summary>
    private Task TypedAsync(ChangeEventArgs typed) => ValueChanged.InvokeAsync(typed.Value?.ToString() ?? "");
}
