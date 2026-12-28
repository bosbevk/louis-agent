using LouisAgent.Web.Components.Arrival;

namespace LouisAgent.Web.Components.Chat.Shell;

/// <summary>
/// What the frame does with the words that say where a person is now: they stand above the chat until the person
/// closes them, sends something or goes to another chat.
/// </summary>
public partial class ChatShell
{
    private ArrivalNotice? _arrival;

    /// <summary>Something the frame shows changed, so draw again.</summary>
    private void Redraw() => InvokeAsync(StateHasChanged);

    /// <summary>Draws again as the runner asks; a turn under way, or news of its own, is past the arrival.</summary>
    private void OnRunnerChanged() => InvokeAsync(() =>
    {
        if (Runner.Streaming || Runner.Notice is not null) _arrival?.Dismiss();
        StateHasChanged();
    });

    /// <summary>Closed by hand: on to the message box.</summary>
    private void CloseArrival() => _focusDraft = true;
}
