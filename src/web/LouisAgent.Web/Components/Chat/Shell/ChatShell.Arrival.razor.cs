using LouisAgent.Web.Access;
using LouisAgent.Web.Controls.Labels;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace LouisAgent.Web.Components.Chat.Shell;

/// <summary>
/// The words that say where a person is now, after they changed home or company: taken once, shown above the chat and
/// given the focus, until they close it, send something or go to another chat.
/// </summary>
public partial class ChatShell
{
    private string? _arrival;
    private Notice? _arrivalNotice;
    private bool _focusArrival;

    [Inject] private IServiceProvider Services { get; set; } = default!;

    /// <summary>Asks for the words after the first draw, and gives them the focus once they are drawn.</summary>
    private async Task FollowArrivalAsync(bool isFirstDraw)
    {
        if (_focusArrival && _arrivalNotice is not null)
        {
            _focusArrival = false;
            await _arrivalNotice.FocusAsync();
        }

        if (!isFirstDraw) return;

        var access = Services.GetService<IAccountAccess>() ?? NoAccountAccess.Instance;
        _arrival = await access.TakeArrivalNoticeAsync();
        if (_arrival is null) return;

        _focusArrival = true;
        StateHasChanged();
    }

    /// <summary>Something the frame shows changed, so draw again.</summary>
    private void Redraw() => InvokeAsync(StateHasChanged);

    /// <summary>Draws again as the runner asks; a turn under way, or news of its own, is past the arrival.</summary>
    private void OnRunnerChanged()
    {
        if (Runner.Streaming || Runner.Notice is not null) _arrival = null;
        Redraw();
    }

    /// <summary>Closed by hand: on to the message box.</summary>
    private void CloseArrival()
    {
        _arrival = null;
        _focusDraft = true;
    }
}
