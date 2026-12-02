using System.Net;
using System.Net.Sockets;
using System.Text;
using LouisAgent.Abstractions.Web.Browsing;
using LouisAgent.Abstractions.Web.Messages;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Web.Browsing;
using LouisAgent.Core.Web.Browsing.Chrome;
using LouisAgent.Testing;

namespace LouisAgent.Core.Web.Tests.Browsing;

/// <summary>
/// The guarded headless browser, without a real Chrome: a visit to a browser that doesn't answer, or whose answer
/// can't be used, fails at once and says why, never hangs; its waits and its page cap are the host's. The live checks
/// of its guards need a browser, and are the integration tests'.
/// </summary>
public class ChromeWebBrowserTests
{
    /// <summary>A browser that doesn't answer is a failure that names its address.</summary>
    [Test]
    public void ABrowserThatDoesntAnswer_IsAWebBrowserException_SayingSo() =>
        Assert.That(
            () => new ChromeWebBrowser(Nowhere, new WebLimits()).VisitAsync(new Uri("https://example.com/")),
            Throws.TypeOf<WebBrowserException>().With.Message.Contains("127.0.0.1:1"));

    /// <summary>
    /// A browser whose version answer names no DevTools WebSocket can't be reached, and the failure says that, in
    /// plain words, rather than a null somewhere inside.
    /// </summary>
    [Test]
    public async Task ABrowserWhoseVersionNamesNoWebSocket_SaysSo()
    {
        using var chrome = new VersionOnly("{}");
        var serving = chrome.ServeOnceAsync();

        var visit = () =>
            new ChromeWebBrowser(chrome.Address, new WebLimits()).VisitAsync(new Uri("https://example.com/"));

        Assert.That(visit, Throws.TypeOf<WebBrowserException>()
            .With.Message.Contains(MessageText.Format(WebToolMessage.BrowserNamesNoWebSocket)));
        await serving;
    }

    /// <summary>A visit's budget is the host's load and settle waits and the margin; with today's, a minute.</summary>
    [Test]
    public void AVisitsBudget_IsTheHostsWaits_AndTheMargin()
    {
        var limits = new WebLimits
        {
            PageLoadTimeout = TimeSpan.FromSeconds(5),
            PageSettleTimeout = TimeSpan.FromSeconds(3)
        };

        var budgets = (new ChromeWebBrowser(Nowhere, limits).Budget,
            new ChromeWebBrowser(Nowhere, new WebLimits()).Budget);

        Assert.That(budgets, Is.EqualTo((TimeSpan.FromSeconds(28), TimeSpan.FromSeconds(60))));
    }

    /// <summary>The browser's pages wait on the process's gate for the host's cap.</summary>
    [Test]
    public void TheBrowsersPages_WaitOnTheProcesssGate_ForTheHostsCap()
    {
        var browser = new ChromeWebBrowser(Nowhere, new WebLimits { BrowserPages = 2 });

        Assert.That(browser.Pages, Is.SameAs(PageGate.For(2)));
    }

    /// <summary>A Chrome address nothing answers on.</summary>
    private static readonly Uri Nowhere = new("http://127.0.0.1:1");

    /// <summary>A stand-in for Chrome that answers its version question once, on a free local port, as told.</summary>
    private sealed class VersionOnly : IDisposable
    {
        private readonly HttpListener _listener = new();
        private readonly string _answer;

        /// <summary>Listens on a free local port, to answer the version question with this JSON.</summary>
        public VersionOnly(string answer)
        {
            _answer = answer;
            Address = new Uri($"http://127.0.0.1:{FreePort()}/");
            _listener.Prefixes.Add(Address.ToString());
            _listener.Start();
        }

        /// <summary>Where the stand-in answers.</summary>
        public Uri Address { get; }

        /// <summary>Answers the one question that comes.</summary>
        public async Task ServeOnceAsync()
        {
            var context = await _listener.GetContextAsync();
            byte[] body = Encoding.UTF8.GetBytes(_answer);
            context.Response.ContentType = "application/json";
            await context.Response.OutputStream.WriteAsync(body);
            context.Response.Close();
        }

        /// <summary>Stops listening.</summary>
        public void Dispose() => _listener.Close();

        /// <summary>A local port nothing listens on now.</summary>
        private static int FreePort()
        {
            var probe = new TcpListener(IPAddress.Loopback, 0);
            probe.Start();
            int port = ((IPEndPoint)probe.LocalEndpoint).Port;
            probe.Stop();
            return port;
        }
    }
}
