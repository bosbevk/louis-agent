namespace LouisAgent.Abstractions.Web.Browsing;

/// <summary>
/// The guarded headless browser every user of a browser goes through, so its guards live in one place. A problem a
/// user can act on throws <c>WebBrowserException</c>, from the web contracts' project.
/// </summary>
public interface IWebBrowser
{
    /// <summary>
    /// Loads a page with every request it makes put to the render policy and no WebSockets, keeps the bodies of the
    /// responses <paramref name="capture"/> picks (the page's own data, as a shop's catalogue), and ends at once when
    /// cancelled.
    /// </summary>
    /// <param name="session">
    /// The cookies the visit starts with; with one, or a script, the visit has a browser context of its own.
    /// </param>
    /// <param name="script">One script of ours, run once the page has loaded; its result is the visit's. Never model
    /// text.</param>
    /// <param name="readySelector">With <paramref name="capture"/>: the visit is done once a captured answer is in and an
    /// element matching this selector is drawn, not when the page goes quiet, which a shop's page never does.</param>
    Task<BrowserVisit> VisitAsync(Uri url, Func<Uri, bool>? capture = null, BrowserSession? session = null,
        string? script = null, string? readySelector = null, CancellationToken cancellationToken = default);
}
