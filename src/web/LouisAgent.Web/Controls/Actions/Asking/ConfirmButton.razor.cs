using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Controls.Actions.Asking;

/// <summary>
/// A press that asks first where it has a question, such as before deleting: pressed, it shows its question with a
/// yes and a no, and the yes does it; with no question it does it at once.
/// </summary>
public partial class ConfirmButton
{
    private bool _asking;

    /// <summary>What the press says, and after "Yes," on its yes.</summary>
    [Parameter, EditorRequired] public string Text { get; set; } = "";

    /// <summary>The question it asks first; none does it at once.</summary>
    [Parameter] public string? Question { get; set; }

    /// <summary>What the no says.</summary>
    [Parameter] public string NoText { get; set; } = "No";

    /// <summary>Whether it can't be pressed now, such as while it is being done.</summary>
    [Parameter] public bool Busy { get; set; }

    /// <summary>Told when it is to be done: pressed with no question, or its yes pressed.</summary>
    [Parameter] public EventCallback OnConfirmed { get; set; }

    /// <summary>What the yes says: the press's words after "Yes,".</summary>
    private string YesText => $"Yes, {Text.ToLowerInvariant()}";

    /// <summary>Pressed: asks its question, or does it at once.</summary>
    private Task PressedAsync()
    {
        if (Question is null) return OnConfirmed.InvokeAsync();
        _asking = true;
        return Task.CompletedTask;
    }

    /// <summary>The yes: the question goes, and it is done.</summary>
    private Task YesAsync()
    {
        _asking = false;
        return OnConfirmed.InvokeAsync();
    }

    /// <summary>The no: back to the press.</summary>
    private void No() => _asking = false;
}
