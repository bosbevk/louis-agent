using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Controls.Forms;

/// <summary>
/// What a form has to say: what just happened, or what went wrong, as a line and a list of what didn't pass under it.
/// Nothing to say draws nothing.
/// </summary>
public partial class FormNotice
{
    /// <summary>The line to say; none draws nothing.</summary>
    [Parameter]
    public string? Message { get; set; }

    /// <summary>The messages to list under the line, when a body didn't pass.</summary>
    [Parameter]
    public IReadOnlyList<string> Details { get; set; } = [];

    /// <summary>Whether it's bad news, drawn as such.</summary>
    [Parameter]
    public bool IsError { get; set; }
}
