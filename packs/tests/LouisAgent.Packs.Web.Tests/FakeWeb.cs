using LouisAgent.Core.Pricing.Rates;
using System.Net;
using System.Text;
using System.Text.Json;
using LouisAgent.Abstractions.Web.Rendering;
using LouisAgent.Abstractions.Web.Search;
using LouisAgent.Core.Config;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Prompting;
using LouisAgent.Core.Agent;
using Microsoft.Extensions.AI;
using LouisAgent.Core.Web;
using LouisAgent.Core.Web.Fetching;
using LouisAgent.Core.Web.Search;
using LouisAgent.Core.Web.Rendering;
using LouisAgent.Core.Web.Rendering.Providers;
using LouisAgent.Core.Web.Search.Providers;

namespace LouisAgent.Packs.Web.Tests;

/// <summary>
/// A web that is a stub, with no network: pages, search answers, a public DNS, and the tools on them, shared by the
/// web tests.
/// </summary>
internal static class FakeWeb
{
    /// <summary>A DuckDuckGo results page: an advert, a plain result and one behind DuckDuckGo's redirect.</summary>
    public const string DuckDuckGoHtml = """
        <div class="result results_links results_links_deep result--ad">
          <a rel="nofollow" class="result__a" href="https://ads.example.com/buy">Buy now</a>
          <a class="result__snippet" href="https://ads.example.com/buy">Sponsored</a>
        </div>
        <div class="result results_links results_links_deep web-result ">
          <a rel="nofollow" class="result__a" href="https://learn.microsoft.com/dotnet/whats-new">What&#x27;s new in .NET <b>10</b></a>
          <a class="result__snippet" href="https://learn.microsoft.com/dotnet/whats-new">New features for the <b>runtime</b> &amp; SDK.</a>
        </div>
        <div class="result results_links results_links_deep web-result ">
          <a rel="nofollow" class="result__a" href="//duckduckgo.com/l/?uddg=https%3A%2F%2Fgithub.com%2Fdotnet%2Fcore&amp;rut=abc">dotnet/core</a>
          <a class="result__snippet" href="#">Release notes</a>
        </div>
        """;

    /// <summary>An article with the parts a reader drops: a script, a menu, a style and a footer.</summary>
    public const string ArticleHtml = """
        <html><head><title>Guide &amp; Notes</title><script>alert('x')</script></head>
        <body>
          <nav><a href="/home">Home</a></nav>
          <main>
            <h1>Install</h1>
            <p>Run the <code>dotnet</code> CLI. See <a href="/docs/setup">setup docs</a> or <a href="#top">top</a>.</p>
            <ul><li>First</li><li>Second</li></ul>
            <pre><code>dotnet new console
        dotnet run</code></pre>
            <style>.x{color:red}</style>
          </main>
          <footer>Copyright</footer>
        </body></html>
        """;

    /// <summary>Google's Custom Search answer with two results, one marked up and one with no snippet.</summary>
    public const string GoogleJson = """
        {"items":[
          {"title":"What's new in <b>.NET 10</b>","link":"https://learn.microsoft.com/a","snippet":"Runtime &amp; SDK"},
          {"title":"Second","link":"https://example.org/b","snippet":""}
        ]}
        """;

    /// <summary>A DNS that finds every host at one public address, so the guard lets each request through.</summary>
    public static Task<IPAddress[]> PublicDns(string host, CancellationToken _) =>
        Task.FromResult(new[] { IPAddress.Parse("93.184.216.34") });

    /// <summary>
    /// The web tools on a web that answers as told, today's web limits, and the search and renderer given.
    /// </summary>
    public static WebTools WebToolsOn(Func<HttpRequestMessage, HttpResponseMessage> respond,
        IWebSearchProvider? search = null, Func<string, CancellationToken, Task<IPAddress[]>>? dns = null,
        IPageRenderer? renderer = null)
    {
        var fetcher = new PageFetcher(new WebLimits(), new StubHandler(respond), dns ?? PublicDns);
        return new WebTools(search ?? new FakeSearch(), fetcher, renderer);
    }

    /// <summary>Tavily's extract answer for one product page.</summary>
    public const string ExtractJson = """
        {"results":[{"url":"https://www.pnp.co.za/pnp-large-eggs-6-pack/p/118676_EA","raw_content":"# PnP Large Eggs 6 Pack\n\nR34.99\n\nAdd to cart"}],
         "failed_results":[],"response_time":1.2}
        """;

    /// <summary>A client whose every request is answered as told.</summary>
    public static HttpClient Http(Func<HttpRequestMessage, HttpResponseMessage> respond) =>
        new(new StubHandler(respond));

    /// <summary>A 200 answer with this page, as HTML unless another type is given.</summary>
    public static HttpResponseMessage Html(string html, string mediaType = "text/html") =>
        new(HttpStatusCode.OK) { Content = new StringContent(html, Encoding.UTF8, mediaType) };

    /// <summary>A search provider of our own: it keeps the last question and answers with the results given.</summary>
    public sealed class FakeSearch(params WebSearchResult[] results) : IWebSearchProvider
    {
        /// <summary>The last question it was asked; none before the first.</summary>
        public WebSearchQuery? Last { get; private set; }

        /// <summary>What the tools call it.</summary>
        public string Name => "FakeSearch";

        /// <summary>Keeps the question and answers with the results it was given.</summary>
        public Task<IReadOnlyList<WebSearchResult>> SearchAsync(WebSearchQuery query,
            CancellationToken cancellationToken = default)
        {
            Last = query;
            return Task.FromResult<IReadOnlyList<WebSearchResult>>(results);
        }
    }

    /// <summary>Tavily's search answer: a product, a result with no content, and one with no address.</summary>
    public const string TavilyJson = """
        {"query":"beef mince","results":[
          {"title":"Beef Mince 500g | Checkers","url":"https://www.checkers.co.za/product/beef-mince-500g","content":"Beef Mince 500g  R64.99","score":0.9},
          {"title":"Second","url":"https://example.org/b","content":""},
          {"title":"No url","content":"x"}
        ],"response_time":0.4}
        """;
}
