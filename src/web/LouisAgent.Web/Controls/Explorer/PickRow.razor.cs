using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Controls.Explorer;

/// <summary>
/// One row of a list a person picks from and opens, such as a changed file: a tick to pick it, its name and a
/// quieter detail pressed to open it, a letter for what it is, and any other action at its end; the open row marked.
/// </summary>
public partial class PickRow
{
    /// <summary>What it names.</summary>
    [Parameter, EditorRequired] public string Name { get; set; } = "";

    /// <summary>A quieter detail beside or under the name, such as its folder; none for none.</summary>
    [Parameter] public string? Detail { get; set; }

    /// <summary>On a hover: what it names in full.</summary>
    [Parameter] public string? Hint { get; set; }

    /// <summary>Whether the detail sits under the name, for a long one, rather than beside it.</summary>
    [Parameter] public bool Stacked { get; set; }

    /// <summary>Whether it is the one open.</summary>
    [Parameter] public bool Selected { get; set; }

    /// <summary>Whether it has a tick to pick it; a row a person only opens has none.</summary>
    [Parameter] public bool Pickable { get; set; } = true;

    /// <summary>Whether it is picked.</summary>
    [Parameter] public bool Picked { get; set; }

    /// <summary>A letter for what it is, such as M for a modified file, in its own colour; none for none.</summary>
    [Parameter] public string? Letter { get; set; }

    /// <summary>Told when its tick is pressed.</summary>
    [Parameter] public EventCallback OnPick { get; set; }

    /// <summary>Told when its name is pressed, to open it.</summary>
    [Parameter] public EventCallback OnOpen { get; set; }

    /// <summary>Any other action at its end, such as Merge.</summary>
    [Parameter] public RenderFragment? End { get; set; }
}
