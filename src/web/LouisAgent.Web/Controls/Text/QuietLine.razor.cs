using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Controls.Text;

/// <summary>A quiet line of words, said softly beside what matters: an empty list, a loading, a note.</summary>
public partial class QuietLine
{
    /// <summary>The words.</summary>
    [Parameter, EditorRequired] public string Text { get; set; } = "";
}
