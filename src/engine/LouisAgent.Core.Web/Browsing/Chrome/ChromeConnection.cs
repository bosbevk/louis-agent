using System.Net;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Text.Json;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Abstractions.Web.Browsing;
using LouisAgent.Abstractions.Web.Messages;
using LouisAgent.Abstractions.Web.Messages.Holes.Rendering;
using PuppeteerSharp;

namespace LouisAgent.Core.Web.Browsing.Chrome;

/// <summary>
/// Connects to our headless Chrome over its DevTools protocol, a new connection each visit, so a browser restart costs
/// nothing. Chrome answers its DevTools address only by IP or as localhost, so a service name, a compose stack's
/// browser, is resolved first; outside that network the browser is the one published on this machine.
/// </summary>
/// <param name="browserUrl">Where Chrome's DevTools answer.</param>
/// <param name="resolve">How a host name becomes addresses.</param>
internal sealed class ChromeConnection(Uri browserUrl, Func<string, CancellationToken, Task<IPAddress[]>> resolve)
{
    /// <summary>One client for every visit's question to Chrome, kept for the process as .NET advises.</summary>
    private static readonly HttpClient Http = new();

    /// <summary>
    /// Connects to the browser by the WebSocket its own version answer names, sent to the address we resolved; a
    /// browser that can't be reached is a failure that says why.
    /// </summary>
    public async Task<IBrowser> ConnectAsync(CancellationToken cancellationToken)
    {
        try
        {
            var resolved = await ByAddressAsync(cancellationToken);
            var version = await Http.GetFromJsonAsync<ChromeVersion>(new Uri(resolved, "/json/version"),
                JsonSerializerOptions.Web, cancellationToken);
            // A version answer with no WebSocket can't be connected to; the failure below says so in plain words.
            if (version?.WebSocketDebuggerUrl is not { Length: > 0 } webSocket)
                throw new InvalidOperationException(MessageText.Format(WebToolMessage.BrowserNamesNoWebSocket));
            var named = new Uri(webSocket);

            // Chrome writes its own idea of its host into that address; the WebSocket must go to the one we resolved.
            var reachable = new UriBuilder(named)
            {
                Host = resolved.DnsSafeHost,
                Port = resolved.Port > 0 ? resolved.Port : named.Port
            }.Uri;
            var options = new ConnectOptions { BrowserWSEndpoint = reachable.ToString() };
            return await Puppeteer.ConnectAsync(options);
        }
        catch (Exception ex) when (ex is not OperationCanceledException and not OutOfMemoryException)
        {
            var unreachable = new BrowserUnreachableHoles(browserUrl.ToString(), ex.Message);
            throw new WebBrowserException(MessageText.Format(WebToolMessage.BrowserUnreachable, unreachable));
        }
    }

    /// <summary>The browser's address with its host as an IP or as localhost, which Chrome answers.</summary>
    private async Task<Uri> ByAddressAsync(CancellationToken cancellationToken)
    {
        if (browserUrl.IsLoopback || IPAddress.TryParse(browserUrl.Host.Trim('[', ']'), out _)) return browserUrl;

        try
        {
            // A service name, the compose network's or a pod's, resolves to the browser's address.
            var addresses = await resolve(browserUrl.DnsSafeHost, cancellationToken);
            var address = addresses.FirstOrDefault(a => a.AddressFamily == AddressFamily.InterNetwork) ??
                          addresses.First();
            return new UriBuilder(browserUrl) { Host = address.ToString() }.Uri;
        }
        catch
        {
            // Outside that network the name doesn't exist: the browser is then the one published on this machine.
            return new UriBuilder(browserUrl) { Host = "localhost" }.Uri;
        }
    }
}
