using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Controls.Dropdowns.Items;

/// <summary>
/// A line in a <see cref="Dropdown"/> that does nothing when pressed: its words, a small note beside them, and a
/// value at its end, such as what this chat cost; or with a badge before it, who is signed in.
/// </summary>
public partial class MenuText
{
    /// <summary>The line's words.</summary>
    [Parameter, EditorRequired] public string Text { get; set; } = "";

    /// <summary>A small note beside or under the words.</summary>
    [Parameter] public string? Note { get; set; }

    /// <summary>A value at the line's end, in bold.</summary>
    [Parameter] public string? Value { get; set; }

    /// <summary>A round badge before the words, such as a person's initial.</summary>
    [Parameter] public string? Badge { get; set; }
}
