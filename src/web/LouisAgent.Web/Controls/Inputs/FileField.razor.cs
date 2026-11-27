using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;

namespace LouisAgent.Web.Controls.Inputs;

/// <summary>
/// One labelled box for a file: what the file is for over Blazor's own <c>InputFile</c>, and under it the name of the
/// file chosen, or that none is.
/// </summary>
/// <remarks>
/// Adapter, as the fields are: the label and the look ours, choosing and reading the file Microsoft's.
/// </remarks>
public partial class FileField
{
    /// <summary>What the file is for, over the box.</summary>
    [Parameter, EditorRequired] public string Label { get; set; } = "";

    /// <summary>The kinds of file it takes, such as <c>.xlsx</c>.</summary>
    [Parameter] public string? Accept { get; set; }

    /// <summary>The name of the file chosen; none when none is.</summary>
    [Parameter] public string? Chosen { get; set; }

    /// <summary>What the line under the box says when no file is chosen.</summary>
    [Parameter] public string NoneChosen { get; set; } = "No file chosen";

    /// <summary>Told when a file is chosen.</summary>
    [Parameter] public EventCallback<InputFileChangeEventArgs> OnChange { get; set; }

    /// <summary>Whether a file can't be chosen now.</summary>
    [Parameter] public bool Disabled { get; set; }
}
