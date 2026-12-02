using System.Net;
using LouisAgent.Abstractions.Logging;
using LouisAgent.Core.Logging;
using LouisAgent.Core.Web.Browsing.Policy;
using LouisAgent.Core.Web.Messages;
using LouisAgent.Core.Web.Messages.Holes.Rendering;
using Microsoft.Extensions.Logging;
using PuppeteerSharp;

namespace LouisAgent.Core.Web.Browsing.Chrome;

/// <summary>
/// Guards every request a page makes: each is put to <see cref="RenderPolicy"/> and made, refused or ended, and no
/// WebSocket can be opened at all. Request interception doesn't see WebSockets, nor does Chrome's address blocking, and
/// the browser shares a network with a product's app, so a page could otherwise open one to an internal address.
/// </summary>
internal static class RequestGuard
{
    private static readonly ILogger Log = AgentLogging.LoggerFactory.CreateLogger(typeof(RequestGuard).FullName!);

    /// <summary>Runs before a page's scripts in every frame: a WebSocket can't be made.</summary>
    private const string NoWebSockets = """
        Object.defineProperty(globalThis, 'WebSocket', {
            value: function () { throw new Error('WebSocket is blocked'); },
            writable: false,
            configurable: false
        });
        """;

    /// <summary>
    /// Sets the guard on a page before it loads; when the page's own address is refused, the address is handed to
    /// <paramref name="onRefusedPage"/> so the visit's failure can name it.
    /// </summary>
    public static async Task GuardAsync(IPage page, Uri visited,
        Func<string, CancellationToken, Task<IPAddress[]>> resolve, Action<string> onRefusedPage)
    {
        await page.EvaluateExpressionOnNewDocumentAsync(NoWebSockets);
        await page.SetRequestInterceptionAsync(true);
        // An event handler is async void: an exception escaping it would end the process, every open chat with it, so
        // nothing may. A request that can't be decided or answered is ended, never made.
        page.Request += async (_, e) => await DecideAsync(page, e.Request, visited, resolve, onRefusedPage);
    }

    /// <summary>Makes, refuses or ends one request, by the policy's verdict; never throws.</summary>
    private static async Task DecideAsync(IPage page, IRequest request, Uri visited,
        Func<string, CancellationToken, Task<IPAddress[]>> resolve, Action<string> onRefusedPage)
    {
        bool answered = false;
        try
        {
            var verdict = Uri.TryCreate(request.Url, UriKind.Absolute, out var target)
                ? await RenderPolicy.DecideAsync(target, request.ResourceType, resolve)
                : RenderVerdict.Refuse;
            if (verdict == RenderVerdict.Allow)
            {
                await request.ContinueAsync();
                answered = true;
                return;
            }

            if (verdict == RenderVerdict.Refuse) Refused(page, request, visited, onRefusedPage);
            await request.AbortAsync(RequestAbortErrorCode.BlockedByClient);
            answered = true;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            var unhandled = new RenderRequestUnhandledHoles(request.Url, visited.ToString(), ex.Message);
            Log.Log(LogLevel.Warning, WebLogMessage.RenderRequestUnhandled, unhandled);
            // Not answered yet: ended now, not left until the page's timeout. Not made either.
            if (!answered) await EndQuietlyAsync(request);
        }
    }

    /// <summary>Logs a refused request, and says so when it was the page's own address.</summary>
    private static void Refused(IPage page, IRequest request, Uri visited, Action<string> onRefusedPage)
    {
        if (request.IsNavigationRequest && request.Frame == page.MainFrame) onRefusedPage(request.Url);
        var refused = new RenderRequestRefusedHoles(request.Url, visited.ToString());
        Log.Log(LogLevel.Warning, WebLogMessage.RenderRequestRefused, refused);
    }

    /// <summary>Ends a request that went wrong; a page already gone took the request with it.</summary>
    private static async Task EndQuietlyAsync(IRequest request)
    {
        try
        {
            await request.AbortAsync(RequestAbortErrorCode.Failed);
        }
        catch (Exception again) when (again is not OutOfMemoryException)
        {
            // The page is gone, and the request with it.
        }
    }
}
