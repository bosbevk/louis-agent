using LouisAgent.Composition.Web.Rendering;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Composition.Tools;
using LouisAgent.Core.Pricing.Rates;
using System.Net;
using System.Text;
using System.Text.Json;
using LouisAgent.Core.Config;
using LouisAgent.Core.Prompting;
using LouisAgent.Core.Agent;
using Microsoft.Extensions.AI;
using LouisAgent.Core.Web;
using LouisAgent.Core.Web.Fetching;
using LouisAgent.Core.Web.Search;
using LouisAgent.Core.Web.Rendering;
using LouisAgent.Core.Web.Rendering.Providers;
using LouisAgent.Core.Web.Search.Providers;
using static LouisAgent.Packs.Web.Tests.FakeWeb;

namespace LouisAgent.Packs.Web.Tests;

/// <summary>
/// ReadRenderedPage: a page a browser has to draw, read through the renderer, Chrome or Tavily's Extract, framed as
/// untrusted, a tool of its own beside the web search.
/// </summary>
public class ReadRenderedPageTests
{
    /// <summary>
    /// A product page that draws its price with JavaScript, which a fetch reads as no text, is rendered by Tavily's
    /// Extract: the key goes in the header, never in the body, and the page is framed like a fetched one.
    /// </summary>
    [Test]
    public async Task ReadRenderedPage_PostsTheUrlToTavilyExtract_AndFramesTheTextAsUntrusted()
    {
        HttpRequestMessage? sent = null;
        string? body = null;
        var renderer = new TavilyPageRenderer("tvly-key", Http(r =>
        {
            sent = r;
            body = r.Content!.ReadAsStringAsync().Result;
            return Html(ExtractJson, "application/json");
        }));

        string result = await WebToolsOn(_ => Html(""), renderer: renderer)
            .ReadRenderedPage("https://www.pnp.co.za/pnp-large-eggs-6-pack/p/118676_EA");

        Assert.That(sent!.Method, Is.EqualTo(HttpMethod.Post));
        Assert.That(sent.RequestUri!.ToString(), Is.EqualTo("https://api.tavily.com/extract"));
        Assert.That(sent.Headers.Authorization!.ToString(), Is.EqualTo("Bearer tvly-key"));
        using var json = JsonDocument.Parse(body!);
        Assert.That(json.RootElement.GetProperty("urls")[0].GetString(),
            Is.EqualTo("https://www.pnp.co.za/pnp-large-eggs-6-pack/p/118676_EA"));
        Assert.That(json.RootElement.GetProperty("extract_depth").GetString(), Is.EqualTo("advanced"),
            "the JavaScript sites are why the tool exists");
        Assert.That(body, Does.Not.Contain("tvly-key"));

        Assert.That(result, Does.StartWith("URL: https://www.pnp.co.za/pnp-large-eggs-6-pack/p/118676_EA"));
        Assert.That(result, Does.Contain("untrusted web content").And.Contain("R34.99"));
    }

    /// <summary>
    /// A page Tavily couldn't render, which it answers with a 200 and the address under failed_results, is an error the
    /// model can act on, not an empty page.
    /// </summary>
    [Test]
    public async Task ReadRenderedPage_ReportsAPageTavilyCouldNotRender()
    {
        var renderer = new TavilyPageRenderer("k",
            Http(_ => Html(
                """{"results":[],"failed_results":[{"url":"https://example.com/x","error":"Failed to fetch URL"}]}""",
                "application/json")));

        string result = await WebToolsOn(_ => Html(""), renderer: renderer).ReadRenderedPage("https://example.com/x");

        Assert.That(result,
            Does.StartWith("Error").And.Contain("https://example.com/x").And.Contain("Failed to fetch URL"));
    }

    /// <summary>With no renderer set up, the tool says what to set, and nothing goes out on the network.</summary>
    [Test]
    public async Task ReadRenderedPage_WithoutAKey_SaysWhatToSet_WithoutANetworkCall()
    {
        var handler = new StubHandler(_ => Html(""));
        var limits = new WebLimits();
        var tools = new WebTools(new FakeSearch(), new PageFetcher(limits, handler, PublicDns),
            PageRendererFactory.Create(new AgentOptions(), limits));

        string result = await tools.ReadRenderedPage("https://example.com/x");

        // Either renderer will do, the headless Chrome we run or Tavily's Extract.
        Assert.That(result, Does.StartWith("Error").And.Contain("Agent:BrowserUrl").And.Contain("Agent:TavilyApiKey"));
        Assert.That(handler.Requests, Is.Empty);
    }

    /// <summary>
    /// The renderer is configuration, Chrome, which costs nothing, or Tavily, so the tool's description says only what
    /// is true of both: slower than FetchUrl, and the address rule.
    /// </summary>
    [Test]
    public void ReadRenderedPage_SaysNoMoreThanIsTrueOfEveryRenderer()
    {
        string description = typeof(WebTools).GetMethod(nameof(WebTools.ReadRenderedPage))!
            .GetCustomAttributes(typeof(System.ComponentModel.DescriptionAttribute), false)
            .Cast<System.ComponentModel.DescriptionAttribute>().Single().Description;
        // A raw string breaks its lines where a space was, and the model reads a break as a space.
        string words = string.Join(' ', description.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

        Assert.That(words, Does.Not.Contain("Tavily").And.Not.Contain("credit"));
        Assert.That(words, Does.Contain("slower than FetchUrl").And.Contain("every request the page makes"));
    }

    /// <summary>
    /// A private address is refused before it is sent anywhere, so an internal address never reaches a third party.
    /// </summary>
    [Test]
    public async Task ReadRenderedPage_RefusesAPrivateAddress_BeforeSendingItAnywhere()
    {
        var tavily = new StubHandler(_ => Html(ExtractJson, "application/json"));
        var renderer = new TavilyPageRenderer("k", new HttpClient(tavily));

        string result = await WebToolsOn(_ => Html(""),
                dns: (_, _) => Task.FromResult(new[] { IPAddress.Parse("10.0.0.5") }), renderer: renderer)
            .ReadRenderedPage("https://intranet.example/secret");

        Assert.That(result, Does.StartWith("Error"));
        Assert.That(tavily.Requests, Is.Empty);
    }

    /// <summary>The factory picks Tavily when its key is set, and the unavailable renderer when nothing is.</summary>
    [Test]
    public void RendererFactory_PicksTavilyWhenTheKeyIsSet()
    {
        var limits = new WebLimits();

        Assert.That(PageRendererFactory.Create(new AgentOptions { TavilyApiKey = "tvly-key" }, limits),
            Is.TypeOf<TavilyPageRenderer>());
        Assert.That(PageRendererFactory.Create(new AgentOptions(), limits), Is.TypeOf<UnavailablePageRenderer>());
    }
}
