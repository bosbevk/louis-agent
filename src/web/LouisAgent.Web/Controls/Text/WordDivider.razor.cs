using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Controls.Text;

/// <summary>
/// A line across with one small word in its middle, such as "or" between two ways to do the same thing.
/// </summary>
public partial class WordDivider
{
    /// <summary>The word.</summary>
    [Parameter, EditorRequired] public string Text { get; set; } = "";
}
