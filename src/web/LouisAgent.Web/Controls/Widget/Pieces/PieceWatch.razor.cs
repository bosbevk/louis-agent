using LouisAgent.Web.Chats;
using LouisAgent.Web.Scripts;
using LouisAgent.Web.Text;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace LouisAgent.Web.Controls.Widget.Pieces;

/// <summary>
/// Watches the page for a piece the visitor selects. A click on a piece, not on a link or a button inside it, rings
/// the piece and tells the widget which one, by its id and heading.
/// </summary>
/// <remarks>
/// A module beside its component, which listens to the page's clicks for as long as a widget is on the page. Where
/// a page holds two widgets of one guide the module keeps both watches and tells the newest, so one that goes
/// leaves the other listening. The widget decides what a pick does, through <see cref="Picked"/>, as a card's
/// click goes up to its chat.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0093-a-script-is-a-module-beside-its-component.md">ADR 0093: a script is a module beside its component</seealso>
public partial class PieceWatch : IAsyncDisposable
{
    private JsModule? _module;
    private DotNetObjectReference<PieceWatch>? _self;

    /// <summary>
    /// The start of this watch, which comes back with the ticket the module gave it and takes back when it goes. A
    /// page can hold two widgets of one guide, and the ticket says which watch is leaving. The start itself is
    /// kept, not only its ticket, because a widget can go while the start is still on its way to the page.
    /// </summary>
    private Task<int>? _watching;

    [Inject] private IJSRuntime JS { get; set; } = null!;

    /// <summary>The site's words, the pieces' tags among them.</summary>
    [Inject]
    private ChatText Text { get; set; } = null!;

    /// <summary>What a pick does: the widget asks the guide about the piece.</summary>
    [Parameter]
    public EventCallback<PageArea> Picked { get; set; }

    /// <summary>The module starts listening once the widget is on the page.</summary>
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (!firstRender) return;
        _module = new JsModule(JS, FrameworkScripts.PieceWatch);
        _self = DotNetObjectReference.Create(this);
        // The tag a piece wears in each state, in the site's words; the module lays it on the pieces it meets.
        var tags = new PieceTags(Text.PieceAsk, Text.PiecePicked, Text.PieceShown);
        _watching = _module.InvokeAsync<int>("watch", _self, tags).AsTask();
        await _watching;
    }

    /// <summary>The module's call: the visitor picked this piece.</summary>
    [JSInvokable]
    public Task Pick(string id, string heading)
    {
        var piece = new PageArea(id, heading);
        return Picked.InvokeAsync(piece);
    }

    /// <summary>
    /// What a piece the guide showed, or a card opened, does: the widget marks it selected, nothing sent.
    /// </summary>
    [Parameter]
    public EventCallback<PageArea> Shown { get; set; }

    /// <summary>
    /// The module's call: the guide showed this piece, or the visitor opened this card, so it is selected.
    /// </summary>
    [JSInvokable("Shown")]
    public Task ShownAsync(string id, string heading)
    {
        var piece = new PageArea(id, heading);
        return Shown.InvokeAsync(piece);
    }

    /// <summary>What letting the pick go does: the widget drops the piece and its chip.</summary>
    [Parameter]
    public EventCallback LetGo { get; set; }

    /// <summary>The module's call: the visitor clicked away from the pieces, or on the picked one again.</summary>
    [JSInvokable("LetGo")]
    public Task LetGoAsync() => LetGo.InvokeAsync();

    /// <summary>Takes the ring off the piece, when the chip is closed.</summary>
    public async Task ClearAsync()
    {
        if (_module is not null) await _module.InvokeVoidAsync("clear");
    }

    /// <summary>Hands its ticket back, so the module stops telling this watch, and lets the module go.</summary>
    public async ValueTask DisposeAsync()
    {
        if (_module is not null && _watching is not null)
        {
            // The start may not be back from the page yet. Its ticket is waited for, so the watch that is about to
            // be set is the one taken off, and the module is never left telling a widget that is gone. A browser
            // that is gone took its listeners with it, and there is nothing to hand back.
            try
            {
                int ticket = await _watching;
                await _module.InvokeVoidAsync("unwatch", ticket);
            }
            catch (JSDisconnectedException)
            {
            }

            await _module.DisposeAsync();
        }

        _self?.Dispose();
    }
}
