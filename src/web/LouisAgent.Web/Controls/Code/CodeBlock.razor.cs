using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Controls.Code;

/// <summary>
/// A block of code or data as it stands, such as a tool's input and what it gave back, in the monospace face, wrapping
/// rather than scrolling the page; the text itself, never read as markup.
/// </summary>
public partial class CodeBlock
{
    /// <summary>The code or data.</summary>
    [Parameter, EditorRequired] public string Text { get; set; } = "";
}
