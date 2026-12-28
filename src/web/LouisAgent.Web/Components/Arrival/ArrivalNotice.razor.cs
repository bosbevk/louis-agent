using LouisAgent.Web.Access;
using LouisAgent.Web.Controls.Labels;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace LouisAgent.Web.Components.Arrival;

/// <summary>
/// Takes the words for where a person is now, once, and draws them as a notice that stays until it is closed or the
/// page dismisses it.
/// </summary>
public partial class ArrivalNotice
{
    private string? _words;
    private Notice? _line;
    private bool _focus;

    [Inject] private IServiceProvider Services { get; set; } = default!;

    /// <summary>Told when the person closes it by hand.</summary>
    [Parameter] public EventCallback OnClose { get; set; }

    /// <summary>Layout classes from where it stands, such as its margins; none for none.</summary>
    [Parameter] public string? Class { get; set; }

    /// <summary>Takes it away, for a page that has moved on.</summary>
    public void Dismiss()
    {
        if (_words is null) return;
        _words = null;
        StateHasChanged();
    }

    /// <summary>Asks for the words after the first draw, and gives them the focus once they are drawn.</summary>
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (_focus && _line is not null)
        {
            _focus = false;
            await _line.FocusAsync();
        }

        if (!firstRender) return;

        var access = Services.GetService<IAccountAccess>() ?? NoAccountAccess.Instance;
        _words = await access.TakeArrivalNoticeAsync();
        if (_words is null) return;

        _focus = true;
        StateHasChanged();
    }

    private async Task CloseAsync()
    {
        _words = null;
        await OnClose.InvokeAsync();
    }
}
