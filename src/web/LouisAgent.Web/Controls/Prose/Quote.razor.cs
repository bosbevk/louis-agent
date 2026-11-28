using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Controls.Prose;

/// <summary>Words someone said, such as an agent's answer, set apart from the page's own by a rule.</summary>
public partial class Quote
{
    /// <summary>What was said.</summary>
    [Parameter, EditorRequired] public string Text { get; set; } = "";
}
