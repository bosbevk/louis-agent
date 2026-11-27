using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Controls.Panels;

/// <summary>
/// What a panel says while it holds nothing yet: a picture, a title, and a line on what will come there.
/// </summary>
public partial class EmptyState
{
    /// <summary>The picture's address; none draws none.</summary>
    [Parameter] public string? Picture { get; set; }

    /// <summary>The title.</summary>
    [Parameter, EditorRequired] public string Title { get; set; } = "";

    /// <summary>The line under it.</summary>
    [Parameter] public string? Text { get; set; }
}
