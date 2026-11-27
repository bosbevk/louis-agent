using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Controls.Forms;

/// <summary>
/// One part of a page of forms, such as a profile's email or password: its heading, a line on it, and what it holds,
/// set off from the part above by a rule.
/// </summary>
public partial class FormSection
{
    /// <summary>What the part is about.</summary>
    [Parameter] public string? Title { get; set; }

    /// <summary>A line under the heading, saying what happens here.</summary>
    [Parameter] public string? Intro { get; set; }

    /// <summary>The part's forms, lists and buttons.</summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }
}
