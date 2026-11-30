using System.Net;
using System.Net.Sockets;
using System.Text;
using LouisAgent.Composition.Messages;
using LouisAgent.Composition.Web.Browsing;
using LouisAgent.Composition.Web.Messages;
using LouisAgent.Core.Web.Browsing;
using LouisAgent.Testing;

namespace LouisAgent.Core.Web.Tests.Browsing;

/// <summary>
/// The guarded headless browser, without a real Chrome: a visit to a browser that doesn't answer, or whose answer
/// can't be used, fails at once and says why, never hangs. The live checks of its guards need a browser, and are the
/// integration tests'.
/// </summary>
public class ChromeWebBrowserTests
{
    /// <summary>A browser that doesn't answer is a failure that names its address.</summary>
    [Test]
    public void ABrowserThatDoesntAnswer_IsAWebBrowserException_SayingSo() =>
        Assert.That(
            () => new ChromeWebBrowser(new Uri("http://127.0.0.1:1")).VisitAsync(new Uri("https://example.com/")),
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

        var visit = () => new ChromeWebBrowser(chrome.Address).VisitAsync(new Uri("https://example.com/"));

        Assert.That(visit, Throws.TypeOf<WebBrowserException>()
            .With.Message.Contains(MessageText.Format(WebToolMessage.BrowserNamesNoWebSocket)));
        await serving;
    }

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
