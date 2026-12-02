using LouisAgent.Abstractions.Web.Browsing;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Web.Abstractions.Browsing;
using LouisAgent.Core.Web.Browsing;

namespace LouisAgent.Core.IntegrationTests.Web.Browsing;

/// <summary>
/// The guarded headless browser on a real Chrome (BROWSER_URL, as the demo stack's browser on 127.0.0.1:9222): it says
/// what it is, keeps the responses a caller asks for, blocks a page's WebSockets and internal addresses, keeps a
/// session's cookies to its own visit, runs one script of ours, and never waits past its budget. Without a browser the
/// live tests don't run.
/// </summary>
[Category("Integration")]
public class ChromeWebBrowserIntegrationTests
{
    /// <summary>The real browser, on today's web limits.</summary>
    private static ChromeWebBrowser Live()
    {
        string url = Outside.Stack("BROWSER_URL", "browser to visit with");
        return new ChromeWebBrowser(new Uri(url!), new WebLimits());
    }

    /// <summary>A page made of this HTML, with no server behind it.</summary>
    private static Uri Page(string html) => new($"data:text/html,{Uri.EscapeDataString(html)}");

    /// <summary>A name a host may give the browser, honest about what it is.</summary>
    private const string Named = "Agent/1.0 (+https://example.test; reads a page on a user's behalf)";

    /// <summary>A shop's area, kept in its cookies.</summary>
    private static readonly BrowserSession
        Malmesbury = new([new BrowserCookie("f34area", "malmesbury", "httpbin.org")]);

    /// <summary>
    /// A page that never goes quiet, as a shop's analytics keep it, and draws its answer after a while.
    /// </summary>
    private static Uri NeverQuiet(string thenDraw) => Page($$"""
        <body>loading</body><script>setInterval(() => fetch('https://httpbin.org/uuid'), 300);
        fetch('https://httpbin.org/json');
        setTimeout(() => { const d = document.createElement('div'); d.className = 'card';
        d.textContent = '{{thenDraw}}'; document.body.appendChild(d); }, 1500);</script>
        """);

    /// <summary>
    /// A browser given a name says it to every site, as a real request's header, and keeps the automation marker as
    /// Chrome reports it.
    /// </summary>
    [Test, Category("Live")]
    public async Task AVisit_SaysWhatItIs_WhenTheBrowserIsGivenAName()
    {
        string url = Outside.Stack("BROWSER_URL", "browser to visit with");
        var browser = new ChromeWebBrowser(new Uri(url!), new WebLimits(), userAgent: Named);

        var echoed = await browser.VisitAsync(new Uri("https://httpbin.org/user-agent"),
            script: "document.body.textContent");
        var marker = await browser.VisitAsync(Page("<body>x</body>"), script: "String(navigator.webdriver)");

        Assert.That(echoed.ScriptResult, Does.Contain(Named));
        Assert.That(marker.ScriptResult, Is.EqualTo("true"));
    }

    /// <summary>
    /// A browser with no name sends Chrome's own, which reads as plain Chrome and holds nothing of ours.
    /// </summary>
    [Test, Category("Live")]
    public async Task AVisit_WithoutAName_SendsChromesOwn()
    {
        var visit = await Live().VisitAsync(Page("<body>x</body>"), script: "navigator.userAgent");

        Assert.That(visit.ScriptResult, Does.Contain("Chrome/").And.Not.Contain("Agent/").And.Not.Contain("behalf"));
    }

    /// <summary>
    /// Of two JSON documents a page fetches, a visit keeps only the one asked for, as a catalogue asks for its search
    /// answer.
    /// </summary>
    [Test, Category("Live")]
    public async Task AVisit_KeepsTheResponsesAskedFor_AndOnlyThose()
    {
        var visit = await Live().VisitAsync(
            Page(
                "<body>page</body><script>fetch('https://httpbin.org/json'); fetch('https://httpbin.org/uuid');</script>"),
            capture: url => url.AbsolutePath == "/json");

        Assert.That(visit.Captured, Has.Count.EqualTo(1));
        Assert.That(visit.Captured[0], Does.Contain("slideshow"));
        Assert.That(visit.Html, Does.Contain("page"));
    }

    /// <summary>
    /// A page's WebSocket is blocked: request interception doesn't see one, and the browser shares a network with the
    /// agent. A public echo server stands in for any address, so "blocked" is told from "couldn't connect anyway",
    /// and a slow request keeps the page open until the socket's outcome lands.
    /// </summary>
    [Test, Category("Live")]
    public async Task APagesWebSocket_IsBlocked()
    {
        var visit = await Live().VisitAsync(Page("""
            <body>waiting</body><script>try { const w = new WebSocket('wss://echo.websocket.org');
            w.onopen = () => document.body.textContent = 'socket-open'; w.onerror = () => document.body.textContent = 'socket-blocked'; }
            catch { document.body.textContent = 'socket-blocked'; } fetch('https://httpbin.org/delay/3');</script>
            """));

        Assert.That(visit.Html, Does.Contain("socket-blocked").And.Not.Contain("socket-open"));
    }

    /// <summary>
    /// A frame a script makes starts as about:blank with a WebSocket of its own, and that one is blocked too.
    /// </summary>
    [Test, Category("Live")]
    public async Task AWebSocketFromAScriptMadeFrame_IsBlocked()
    {
        var visit = await Live().VisitAsync(Page("""
            <body>waiting</body><script>const f = document.createElement('iframe'); document.body.appendChild(f);
            try { const w = new f.contentWindow.WebSocket('wss://echo.websocket.org');
            w.onopen = () => document.body.textContent = 'socket-open'; w.onerror = () => document.body.textContent = 'socket-blocked'; }
            catch { document.body.textContent = 'socket-blocked'; } fetch('https://httpbin.org/delay/3');</script>
            """));

        Assert.That(visit.Html, Does.Contain("socket-blocked").And.Not.Contain("socket-open"));
    }

    /// <summary>A cancelled visit lets its page go at once, not after its timeouts.</summary>
    [Test, Category("Live")]
    public void ACancelledVisit_GivesUpAtOnce_NotAfterItsTimeouts()
    {
        var browser = Live();
        using var cancel = new CancellationTokenSource(TimeSpan.FromSeconds(1));
        var watch = System.Diagnostics.Stopwatch.StartNew();

        Assert.That(() => browser.VisitAsync(new Uri("https://httpbin.org/delay/10"), cancellationToken: cancel.Token),
            Throws.InstanceOf<OperationCanceledException>());
        Assert.That(watch.Elapsed, Is.LessThan(TimeSpan.FromSeconds(5)));
    }

    /// <summary>A visit in a session starts with the session's cookies, as a shop serves by area.</summary>
    [Test, Category("Live")]
    public async Task AVisitInASession_StartsWithItsCookies()
    {
        var visit = await Live().VisitAsync(new Uri("https://httpbin.org/cookies"), session: Malmesbury);

        Assert.That(visit.Html, Does.Contain("malmesbury"));
    }

    /// <summary>
    /// A session's visit has a browser context of its own, dropped after, so one user's area never reaches another's.
    /// </summary>
    [Test, Category("Live")]
    public async Task ASessionsCookies_StayInItsVisit()
    {
        var browser = Live();
        await browser.VisitAsync(new Uri("https://httpbin.org/cookies"), session: Malmesbury);

        var plain = await browser.VisitAsync(new Uri("https://httpbin.org/cookies"));
        var another = await browser.VisitAsync(new Uri("https://httpbin.org/cookies"),
            session: new([new BrowserCookie("f34area", "stellenbosch", "httpbin.org")]));

        Assert.That(plain.Html, Does.Not.Contain("malmesbury"), "a plain visit never sees a session's cookies");
        Assert.That(another.Html, Does.Contain("stellenbosch").And.Not.Contain("malmesbury"));
    }

    /// <summary>A session's visit hands back the cookies the site set.</summary>
    [Test, Category("Live")]
    public async Task TheCookiesASiteSets_AreReturned_FromASessionsVisit()
    {
        var visit = await Live().VisitAsync(new Uri("https://httpbin.org/cookies/set?f34store=655b0c8f"),
            session: new([]));

        Assert.That(visit.Cookies, Has.Some.Matches<BrowserCookie>(c => c.Name == "f34store" && c.Value == "655b0c8f"));
    }

    /// <summary>A script of ours runs once the page has loaded, and what it gives back is the visit's.</summary>
    [Test, Category("Live")]
    public async Task AScript_RunsAfterTheLoad_AndItsResultIsReturned()
    {
        var visit = await Live().VisitAsync(Page("<body>loaded</body>"),
            script: "document.body.textContent + ' and scripted'");

        Assert.That(visit.ScriptResult, Is.EqualTo("loaded and scripted"));
    }

    /// <summary>A script's own requests keep to the address rule: an internal address is refused.</summary>
    [Test, Category("Live")]
    public async Task AScriptsRequests_AreHeldToTheAddressRule()
    {
        var visit = await Live().VisitAsync(Page("<body>x</body>"),
            script: "fetch('http://169.254.169.254/latest/meta-data/').then(() => 'reached', () => 'refused')");

        Assert.That(visit.ScriptResult, Is.EqualTo("refused"));
    }

    /// <summary>A script that throws is the browser's failure, with the script's reason.</summary>
    [Test, Category("Live")]
    public void AScriptThatFails_IsAWebBrowserException_WithItsReason()
    {
        var browser = Live();

        Assert.That(
            () => browser.VisitAsync(Page("<body>x</body>"), script: "(() => { throw new Error('no store here'); })()"),
            Throws.TypeOf<WebBrowserException>().With.Message.Contains("no store here"));
    }

    /// <summary>
    /// A visit that captures ends when it has its answer and, when asked, the element that shows it is drawn; a page
    /// that never goes quiet would otherwise cost the full wait for silence.
    /// </summary>
    [Test, Category("Live")]
    public async Task AVisitThatCaptures_EndsWhenItHasItsAnswer_NotWhenThePageGoesQuiet()
    {
        var watch = System.Diagnostics.Stopwatch.StartNew();

        var visit = await Live().VisitAsync(NeverQuiet("drawn"), capture: url => url.AbsolutePath == "/json",
            readySelector: ".card");

        Assert.That(visit.Captured, Has.Count.EqualTo(1));
        Assert.That(visit.Html, Does.Contain("drawn"), "it waited for the card it was told shows the answer");
        Assert.That(watch.Elapsed, Is.LessThan(TimeSpan.FromSeconds(6)),
            "not the 10 s a page that never goes quiet costs");
    }

    /// <summary>
    /// A visit has a budget for the whole of it, since connecting, opening the page and reading it have no timeouts of
    /// their own: past it, the page is closed and the visit fails with its reason, never hangs.
    /// </summary>
    [Test, Category("Live")]
    public void AVisitThatOutlivesItsBudget_IsAWebBrowserException_NotAHang()
    {
        string url = Outside.Stack("BROWSER_URL", "browser to visit with");
        var browser = new ChromeWebBrowser(new Uri(url!), new WebLimits(), budget: TimeSpan.FromSeconds(2));
        var watch = System.Diagnostics.Stopwatch.StartNew();

        Assert.That(() => browser.VisitAsync(new Uri("https://httpbin.org/delay/10")),
            Throws.TypeOf<WebBrowserException>().With.Message.Contains("within 2 s"));
        Assert.That(watch.Elapsed, Is.LessThan(TimeSpan.FromSeconds(6)));
    }

    /// <summary>A redirect to an internal address is refused inside the browser.</summary>
    [Test, Category("Live")]
    public void ARedirectToAnInternalAddress_IsRefusedInsideTheBrowser()
    {
        var browser = Live();
        var redirect =
            new Uri("https://httpbin.org/redirect-to?url=http%3A%2F%2F169.254.169.254%2Flatest%2Fmeta-data%2F");

        Assert.That(() => browser.VisitAsync(redirect),
            Throws.TypeOf<WebBrowserException>().With.Message.Contains("169.254.169.254"));
    }
}
