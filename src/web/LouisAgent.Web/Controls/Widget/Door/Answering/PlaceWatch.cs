using LouisAgent.Web.Scripts;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace LouisAgent.Web.Controls.Widget.Door.Answering;

/// <summary>
/// Watches the box a page gave the guide in place (F185.2). While the box is on screen its widget answers the door
/// and the guide's page moves; once it scrolls away the widget lets go, so the site's own widget answers again. Only a
/// widget in place watches, and it starts once, however often it draws.
/// </summary>
/// <remarks>
/// <para>
/// Observer, across the browser's edge (Louis's pick "A small PlaceWatch class"): the widget's module watches the box
/// with the browser's own <c>IntersectionObserver</c> and calls <see cref="OnPlaceSeen"/> back through a reference to
/// this object. The answering stays with its <see cref="Answerer"/>, which this only tells to take over or let go, so
/// the widget gains one small part instead of the watch's reference, its callback and its stop.
/// </para>
/// <para>
/// The box counts as seen once a quarter of it shows under the site's header (Louis's pick "A quarter, under the
/// header"), the rule the site's blocks reveal by. The box is the panel itself, by a reference Blazor gives it rather
/// than a selector, so two places on one page each watch their own.
/// </para>
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0093-a-script-is-a-module-beside-its-component.md">ADR 0093: a script is a module beside its component</seealso>
/// <seealso href="https://developer.mozilla.org/en-US/docs/Web/API/Intersection_Observer_API">Intersection Observer API (MDN)</seealso>
/// <seealso href="https://learn.microsoft.com/en-us/aspnet/core/blazor/javascript-interoperability/call-dotnet-from-javascript">Call .NET from JavaScript in Blazor (Microsoft)</seealso>
public sealed class PlaceWatch(Answerer answerer, JsModule module) : IAsyncDisposable
{
    /// <summary>The reference the module calls back through, once the watch has started.</summary>
    private DotNetObjectReference<PlaceWatch>? _self;

    /// <summary>The panel in its place, which the widget's markup hands over.</summary>
    public ElementReference Panel { get; set; }

    /// <summary>
    /// A widget in place asks its module to watch its panel, once; any other way to stand has no place to watch.
    /// </summary>
    public async Task WatchAsync(WidgetLayout standing)
    {
        if (standing != WidgetLayout.InPlace || _self is not null) return;

        _self = DotNetObjectReference.Create(this);
        await module.InvokeVoidAsync("watchPlace", _self, Panel);
    }

    /// <summary>
    /// The module's call: the place came into view, and its widget answers, or it scrolled away, and its widget lets go
    /// of the answering.
    /// </summary>
    [JSInvokable]
    public void OnPlaceSeen(bool inView)
    {
        if (inView) answerer.Take();
        else answerer.LetGo();
    }

    /// <summary>The widget goes: the module stops watching, and the reference is let go.</summary>
    public async ValueTask DisposeAsync()
    {
        if (_self is null) return;

        await module.InvokeVoidAsync("unwatchPlace", Panel);
        _self.Dispose();
        _self = null;
    }
}
