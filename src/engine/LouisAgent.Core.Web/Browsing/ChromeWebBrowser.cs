using System.Net;
using LouisAgent.Composition.Messages;
using LouisAgent.Composition.Web.Browsing;
using LouisAgent.Composition.Web.Messages;
using LouisAgent.Composition.Web.Messages.Holes.Rendering;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Telemetry;
using LouisAgent.Core.Web.Browsing.Chrome;
using PuppeteerSharp;

namespace LouisAgent.Core.Web.Browsing;

/// <summary>
/// The headless Chrome we run, driven over the DevTools protocol by PuppeteerSharp, which connects and downloads no
/// browser; a seam of its own, so a shop's catalogue uses the same guards as the renderer. Per visit: connect, a new
/// page with every request it makes guarded and no WebSockets, the page loaded (the host's load wait at most) and
/// given up to the host's settle wait more for its scripts to fetch what they draw, the responses a caller asked for
/// kept, the page closed and the connection dropped. At most the host's page cap is open at once across the process
/// (<see cref="PageGate"/>), so lookup agents don't open a tab each. A visit with a session (the cookies it starts
/// with) or a script (one of ours, run once the page has loaded) has a browser context of its own, dropped after, and
/// hands back
/// the cookies the site set: one area's store never reaches another visit. A plain visit shares the browser's default
/// context.
/// </summary>
/// <param name="browserUrl">Where Chrome's DevTools answer.</param>
/// <param name="resolve">How a host name becomes addresses; DNS when none is given.</param>
/// <param name="budget">The most a whole visit may take; the load, the settle and a margin when none is given.</param>
/// <param name="userAgent">What every page tells the site it is; Chrome's own when none is given.</param>
/// <param name="limits">The host's page cap and waits; today's when none are given.</param>
public sealed class ChromeWebBrowser(
    Uri browserUrl,
    Func<string, CancellationToken, Task<IPAddress[]>>? resolve = null,
    TimeSpan? budget = null,
    string? userAgent = null,
    WebLimits? limits = null) : IWebBrowser
{
    /// <summary>The one failure the library loses on every page that goes early: no error for that one.</summary>
    static ChromeWebBrowser() => LastChance.Expect(LostContexts.Are);

    /// <summary>What every page this browser opens tells the site it is; null leaves Chrome's own.</summary>
    internal string? UserAgent => userAgent;

    /// <summary>What connecting, opening and reading a page may add to the load and the settle.</summary>
    private static readonly TimeSpan Margin = TimeSpan.FromSeconds(20);

    /// <summary>A normal screen, so a page lays out as it would for a person; a new one for each page.</summary>
    private static ViewPortOptions Screen() => new()
    {
        Width = 1920,
        Height = 1080
    };

    /// <summary>The host's page cap and waits.</summary>
    private readonly WebLimits _limits = limits ?? new WebLimits();

    /// <summary>The gate a visit waits on for a free page: the process's, for the host's cap.</summary>
    internal SemaphoreSlim Pages => PageGate.For(_limits.BrowserPages);

    /// <summary>
    /// The most a whole visit may take: the load and the settle have timeouts of their own, connecting, opening the
    /// page and reading it have none, so without it a render that never came back would be waited on for good.
    /// </summary>
    internal TimeSpan Budget => budget ?? _limits.PageLoadTimeout + _limits.PageSettleTimeout + Margin;

    private readonly Func<string, CancellationToken, Task<IPAddress[]>> _resolve =
        resolve ?? ((host, ct) => Dns.GetHostAddressesAsync(host, ct));

    /// <summary>Visits a page within the budget; past it, the failure and its reason come back at once.</summary>
    public async Task<BrowserVisit> VisitAsync(Uri url, Func<Uri, bool>? capture = null, BrowserSession? session = null,
        string? script = null, string? readySelector = null, CancellationToken cancellationToken = default)
    {
        // Past the budget the visit's token cancels, which closes its page so what hangs on it can end and free its
        // slot; the caller gets the failure and its reason at once, whether or not that happens.
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(Budget);
        var visit = VisitWithinAsync(url, capture, session, script, readySelector, timeout.Token);
        var clock = Task.Delay(Budget, cancellationToken);
        if (await Task.WhenAny(visit, clock) == visit && !timeout.IsCancellationRequested) return await visit;
        if (visit.IsCompletedSuccessfully) return visit.Result;
        cancellationToken.ThrowIfCancellationRequested();
        _ = visit.ContinueWith(t => _ = t.Exception, TaskContinuationOptions.OnlyOnFaulted);
        var budgetHoles = new RenderTimedOutHoles((int)Budget.TotalSeconds);
        var timedOut = new RenderFailedHoles(url.ToString(),
            MessageText.Format(WebToolMessage.RenderTimedOut, budgetHoles));
        throw new WebBrowserException(MessageText.Format(WebToolMessage.RenderFailed, timedOut));
    }

    /// <summary>A visit on a free page slot and a fresh connection, both given back however it ends.</summary>
    private async Task<BrowserVisit> VisitWithinAsync(Uri url, Func<Uri, bool>? capture, BrowserSession? session,
        string? script, string? readySelector, CancellationToken cancellationToken)
    {
        var pages = Pages;
        await pages.WaitAsync(cancellationToken);
        try
        {
            IBrowser browser = await new ChromeConnection(browserUrl, _resolve).ConnectAsync(cancellationToken);
            try
            {
                return await VisitInAsync(browser, url, capture, session, script, readySelector, cancellationToken);
            }
            finally
            {
                browser.Disconnect();
            }
        }
        finally
        {
            pages.Release();
        }
    }

    /// <summary>
    /// The visit on a new page, in a context of its own when it carries a session or a script; the page, and that
    /// context, are closed however it ends.
    /// </summary>
    private async Task<BrowserVisit> VisitInAsync(IBrowser browser, Uri url, Func<Uri, bool>? capture,
        BrowserSession? session, string? script, string? readySelector, CancellationToken cancellationToken)
    {
        IBrowserContext? own = session is not null || script is not null
            ? await browser.CreateBrowserContextAsync()
            : null;
        var page = own is null ? await browser.NewPageAsync() : await own.NewPageAsync();

        // What the site is told: the name the options give, which says who reads and on whose behalf, else Chrome's
        // own; the automation marker is left as Chrome reports it, so a site that refuses automated readers refuses
        // this one.
        if (userAgent is not null) await page.SetUserAgentAsync(userAgent);
        await page.SetViewportAsync(Screen());
        if (session is { Cookies.Count: > 0 }) await page.SetCookieAsync([.. session.Cookies.Select(CookieOf)]);

        // A cancelled turn closes its page, which ends the load or the wait at once and frees its slot: the library's
        // waits take no token.
        using var closeOnCancel = cancellationToken.Register(() => _ = CloseQuietlyAsync(page));
        try
        {
            return await LoadAsync(page, url, capture, script, readySelector, own is not null);
        }
        catch (Exception ex) when (cancellationToken.IsCancellationRequested && ex is not OperationCanceledException)
        {
            throw new OperationCanceledException(null, ex, cancellationToken);
        }
        finally
        {
            await CloseQuietlyAsync(page);
            if (own is not null) await CloseQuietlyAsync(own);
        }
    }

    /// <summary>
    /// Loads the page under the request guard, waits for it to settle or answer, runs the visit's script, and reads
    /// what the visit hands back: the page, the responses kept, the script's answer, and its own context's cookies.
    /// </summary>
    private async Task<BrowserVisit> LoadAsync(IPage page, Uri url, Func<Uri, bool>? capture, string? script,
        string? readySelector, bool ownContext)
    {
        string? refusedPage = null;
        await RequestGuard.GuardAsync(page, url, _resolve, refused => refusedPage = refused);
        // A redirect's body is a failed task the library never awaits: asked for here, so the runtime doesn't report
        // it as lost when it collects it.
        page.Response += (_, e) =>
        {
            if (RedirectBodies.IsRedirect(e.Response)) _ = RedirectBodies.ObserveAsync(e.Response);
        };
        var captured = new CapturedResponses();
        if (capture is not null) captured.Watch(page, capture);

        await GoToAsync(page, url, () => refusedPage);
        var settle = _limits.PageSettleTimeout;
        if (capture is not null) await PageSettle.AnsweredAsync(page, captured.Answered, readySelector, settle);
        else await PageSettle.QuietAsync(page, settle);
        string? scriptResult = script is null ? null : await RunScriptAsync(page, url, script);

        await captured.ReadAsync();
        string html = await page.GetContentAsync();
        // The cookies the site set, only from a context of the visit's own: the default context's are other visits'.
        IReadOnlyList<BrowserCookie>? cookies = ownContext
            ? [.. (await page.GetCookiesAsync()).Select(c => new BrowserCookie(c.Name, c.Value, c.Domain))]
            : null;
        // The bodies taken last, so one read while the page and its cookies were read is kept too.
        return new BrowserVisit(page.Url, html, captured.Bodies(), scriptResult, cookies);
    }

    /// <summary>
    /// Goes to the page within the host's load wait; a load that fails or times out is a failure that says why, naming
    /// the address when the guard refused the page's own.
    /// </summary>
    private async Task GoToAsync(IPage page, Uri url, Func<string?> refusedPage)
    {
        try
        {
            var loading = new NavigationOptions
            {
                Timeout = (int)_limits.PageLoadTimeout.TotalMilliseconds,
                WaitUntil = [WaitUntilNavigation.DOMContentLoaded],
            };
            await page.GoToAsync(url.AbsoluteUri, loading);
        }
        catch (Exception ex) when (ex is NavigationException or TimeoutException)
        {
            var blockedAt = refusedPage() is { } address ? new RenderBlockedAddressHoles(address) : null;
            string reason = blockedAt is null
                ? ex.Message
                : MessageText.Format(WebToolMessage.RenderBlockedAddress, blockedAt);
            var failed = new RenderFailedHoles(url.ToString(), reason);
            throw new WebBrowserException(MessageText.Format(WebToolMessage.RenderFailed, failed));
        }
    }

    /// <summary>
    /// Runs one script of ours once the page has loaded: its requests go through the same guard, so the address rule
    /// holds for them; it answers a string, awaited when it's a promise.
    /// </summary>
    private static async Task<string> RunScriptAsync(IPage page, Uri url, string script)
    {
        try
        {
            return await page.EvaluateExpressionAsync<string>(script);
        }
        catch (EvaluationFailedException ex)
        {
            var scriptFailed = new BrowserScriptFailedHoles(url.ToString(), ex.Message);
            throw new WebBrowserException(MessageText.Format(WebToolMessage.BrowserScriptFailed, scriptFailed));
        }
    }

    /// <summary>A cookie of the session, as the page takes it.</summary>
    private static CookieParam CookieOf(BrowserCookie cookie) => new()
    {
        Name = cookie.Name,
        Value = cookie.Value,
        Domain = cookie.Domain,
        Path = "/"
    };

    /// <summary>Closes a page that may be closing already, or gone with its connection; never throws.</summary>
    private static async Task CloseQuietlyAsync(IPage page)
    {
        try
        {
            if (!page.IsClosed) await page.CloseAsync();
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // Closed already, or the browser went away: either way the page is gone.
        }
    }

    /// <summary>Closes a visit's own context; one gone with the browser is gone already. Never throws.</summary>
    private static async Task CloseQuietlyAsync(IBrowserContext context)
    {
        try
        {
            await context.CloseAsync();
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // The browser went away, and the context with it.
        }
    }
}
