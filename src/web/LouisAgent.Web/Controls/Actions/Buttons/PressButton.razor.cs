using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Controls.Actions.Buttons;

/// <summary>
/// A button drawn as one of the theme's buttons, as <see cref="LinkButton"/> draws a link, for a press that stays on
/// the page, such as Save as PDF: a site gives its words, its kind and what a press does.
/// </summary>
public partial class PressButton
{
    private ElementReference _button;
    private bool _isPressed, _wasOff;

    /// <summary>What the button does, in its words.</summary>
    [Parameter, EditorRequired] public string Text { get; set; } = "";

    /// <summary>Which of the theme's buttons it is drawn as.</summary>
    [Parameter] public ButtonKind Kind { get; set; }

    /// <summary>Its part's name, by which a test or a page's styles find it; none for none.</summary>
    [Parameter] public string? Part { get; set; }

    /// <summary>Told when the button is pressed.</summary>
    [Parameter] public EventCallback OnClick { get; set; }

    /// <summary>Whether the button is off for now.</summary>
    [Parameter] public bool Disabled { get; set; }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        // A browser drops the focus of a button that is turned off, so a pressed one takes it back once it is on.
        bool isOnAgain = _wasOff && !Disabled;
        _wasOff = Disabled;
        if (!isOnAgain || !_isPressed) return;

        _isPressed = false;
        await _button.FocusAsync();
    }

    /// <summary>A press that arrives while the button is off does nothing.</summary>
    private Task PressAsync()
    {
        if (Disabled) return Task.CompletedTask;

        _isPressed = true;
        return OnClick.InvokeAsync();
    }
}
