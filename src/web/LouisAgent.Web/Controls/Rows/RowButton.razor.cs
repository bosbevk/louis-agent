using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Controls.Rows;

/// <summary>A whole row as one button, with an optional second line and space at the end for a figure.</summary>
public partial class RowButton
{
    /// <summary>The row's first line.</summary>
    [Parameter, EditorRequired]
    public string Heading { get; set; } = "";

    /// <summary>What stands under the heading and is read with it.</summary>
    [Parameter]
    public string? SecondLine { get; set; }

    /// <summary>What stands at the end of the row, such as a count.</summary>
    [Parameter]
    public RenderFragment? End { get; set; }

    /// <summary>The page's name for the row, so a page or a test can find it.</summary>
    [Parameter]
    public string? Part { get; set; }

    /// <summary>Whether the row is unavailable.</summary>
    [Parameter]
    public bool Disabled { get; set; }

    /// <summary>What pressing the row does.</summary>
    [Parameter]
    public EventCallback OnClick { get; set; }

    /// <summary>The two lines together, in reading order.</summary>
    private string Label => string.IsNullOrEmpty(SecondLine) ? Heading : $"{Heading} {SecondLine}";

    /// <summary>A press that arrives while the row is disabled does nothing.</summary>
    private Task PressAsync() => Disabled ? Task.CompletedTask : OnClick.InvokeAsync();
}
