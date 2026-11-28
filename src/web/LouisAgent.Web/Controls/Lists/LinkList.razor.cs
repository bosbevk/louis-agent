using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Controls.Lists;

/// <summary>
/// Places to go, one a row: each link's name, and beside it a quiet line on what is there, such as a site's packs and
/// their screens.
/// </summary>
public partial class LinkList
{
    /// <summary>The entries, in the order shown.</summary>
    [Parameter, EditorRequired] public IReadOnlyList<LinkEntry> Entries { get; set; } = [];
}
