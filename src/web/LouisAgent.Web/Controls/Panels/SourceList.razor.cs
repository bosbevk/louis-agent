using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Controls.Panels;

/// <summary>
/// The pages something used or cited, such as a chat's sources: a small heading with how many, then each page with
/// its site's letter, its title and its address written short, opening in a new tab.
/// </summary>
public partial class SourceList
{
    /// <summary>The small heading.</summary>
    [Parameter, EditorRequired] public string Title { get; set; } = "";

    /// <summary>The pages, in the order shown.</summary>
    [Parameter, EditorRequired] public IReadOnlyList<SourceLink> Sources { get; set; } = [];
}
