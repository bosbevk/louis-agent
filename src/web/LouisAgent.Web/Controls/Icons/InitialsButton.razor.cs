using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Controls.Icons;

/// <summary>
/// A small press that shows a few first letters in dots, then its words, such as the sites an answer drew on and how
/// many sources it read.
/// </summary>
public partial class InitialsButton
{
    /// <summary>The first letters, each in its dot, in the order shown.</summary>
    [Parameter, EditorRequired] public IReadOnlyList<string> Initials { get; set; } = [];

    /// <summary>The words after the dots.</summary>
    [Parameter, EditorRequired] public string Text { get; set; } = "";

    /// <summary>What the press does, in words.</summary>
    [Parameter, EditorRequired] public string Title { get; set; } = "";

    /// <summary>Told when it is pressed.</summary>
    [Parameter] public EventCallback OnClick { get; set; }
}
