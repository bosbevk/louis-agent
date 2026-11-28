using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Controls.Explorer;

/// <summary>
/// The small heading over a group of a list's rows, such as Staged: its title, how many it holds, and where the
/// rows can be picked, a tick that picks them all.
/// </summary>
public partial class GroupHead
{
    /// <summary>What the group is.</summary>
    [Parameter, EditorRequired] public string Title { get; set; } = "";

    /// <summary>How many rows it holds.</summary>
    [Parameter] public int Count { get; set; }

    /// <summary>Whether it has a tick that picks every row.</summary>
    [Parameter] public bool Pickable { get; set; }

    /// <summary>Whether every row is picked.</summary>
    [Parameter] public bool AllPicked { get; set; }

    /// <summary>Told whether every row is now to be picked.</summary>
    [Parameter] public EventCallback<bool> OnPickAll { get; set; }

    /// <summary>The tick was pressed: every row is to be picked, or none.</summary>
    private Task PickedAllAsync(ChangeEventArgs ticked) => OnPickAll.InvokeAsync(ticked.Value is true);
}
