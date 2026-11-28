using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Controls.Facts;

/// <summary>
/// A quiet list of a business's facts, such as its hours and where to park, one a line; nothing when there are none.
/// A site's own class gives the list a look of its own.
/// </summary>
public partial class FactList
{
    /// <summary>The facts, in their order.</summary>
    [Parameter, EditorRequired] public IReadOnlyList<string> Facts { get; set; } = [];

    /// <summary>A site's own class for the list, for a look of its own; none for none.</summary>
    [Parameter] public string? Class { get; set; }
}
