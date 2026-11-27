using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Controls.Inputs;

/// <summary>
/// One cell of a row a person fills in, such as a line of a list: a bare box with no label over it, which names itself
/// to a screen reader and in its empty face, and hands back what it holds when the person leaves it.
/// </summary>
public partial class CellBox
{
    /// <summary>What the cell is, said to a screen reader and shown while it is empty.</summary>
    [Parameter, EditorRequired] public string Label { get; set; } = "";

    /// <summary>What it holds.</summary>
    [Parameter] public string Value { get; set; } = "";

    /// <summary>Told what it holds when the person leaves it.</summary>
    [Parameter] public EventCallback<string> ValueChanged { get; set; }

    /// <summary>The person left the box: handed back as it stands.</summary>
    private Task LeftAsync(ChangeEventArgs left) => ValueChanged.InvokeAsync(left.Value?.ToString() ?? "");
}
