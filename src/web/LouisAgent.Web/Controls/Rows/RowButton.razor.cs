using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Controls.Rows;

/// <summary>
/// A whole row as one button, with an optional second line and something at its end. A screen reader hears all three
/// as its name.
/// </summary>
public partial class RowButton
{
    private ElementReference _button;
    private bool _isPressed, _wasOff;

    /// <summary>The row's first line.</summary>
    [Parameter, EditorRequired]
    public string Heading { get; set; } = "";

    /// <summary>What stands under the heading.</summary>
    [Parameter]
    public string? SecondLine { get; set; }

    /// <summary>
    /// What stands at the end of the row, such as a count or an arrow. It is read as part of the button's name, so an
    /// arrow that only decorates takes aria-hidden.
    /// </summary>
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

    /// <summary>Whether it is the one the person is on now.</summary>
    [Parameter]
    public bool Current { get; set; }

    /// <summary>Puts the focus on the row, as a page does when the row that was pressed is gone.</summary>
    public ValueTask FocusAsync() => _button.FocusAsync();

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        // A browser drops the focus of a button that is turned off, so a pressed row takes it back once it is on.
        bool isOnAgain = _wasOff && !Disabled;
        _wasOff = Disabled;
        if (!isOnAgain || !_isPressed) return;

        _isPressed = false;
        await _button.FocusAsync();
    }

    /// <summary>A press that arrives while the row is disabled does nothing.</summary>
    private Task PressAsync()
    {
        if (Disabled) return Task.CompletedTask;

        _isPressed = true;
        return OnClick.InvokeAsync();
    }
}
