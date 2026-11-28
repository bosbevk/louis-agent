using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Controls.Workspace;

/// <summary>
/// A file's code beside its line numbers. The code's box is left empty for a script to fill with the code coloured
/// by its language, so Blazor never draws over the colouring; the page hands the box to the script through
/// <see cref="Element"/>.
/// </summary>
public partial class CodeView
{
    /// <summary>The line numbers, one a line.</summary>
    [Parameter] public string Gutter { get; set; } = "";

    /// <summary>The box the code goes in, for the script that colours it.</summary>
    public ElementReference Element { get; private set; }
}
