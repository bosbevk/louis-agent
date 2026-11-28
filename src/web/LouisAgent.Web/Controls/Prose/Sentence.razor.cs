using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Controls.Prose;

/// <summary>
/// A paragraph of running text built from smaller controls, such as words in a tone and a link, read as one sentence.
/// </summary>
public partial class Sentence
{
    /// <summary>The sentence's words and links.</summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }

    /// <summary>The page's name for it, so a page or a test can find it; none for none.</summary>
    [Parameter] public string? Part { get; set; }

    /// <summary>Whether it is a part's summary, drawn in the summary's look.</summary>
    [Parameter] public bool Summary { get; set; }

    /// <summary>The paragraph's classes: a sentence, and a summary when it is one.</summary>
    private string Classes => Summary ? "sentence summary" : "sentence";
}
