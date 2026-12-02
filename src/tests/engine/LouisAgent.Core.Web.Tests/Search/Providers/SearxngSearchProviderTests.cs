using System.Net;
using System.Text;
using System.Web;
using LouisAgent.Abstractions.Web.Search;
using LouisAgent.Core.Config;
using LouisAgent.Core.Web.Abstractions.Choices;
using LouisAgent.Core.Web.Abstractions.Search;
using LouisAgent.Core.Web.Search;
using LouisAgent.Core.Web.Search.Providers;

namespace LouisAgent.Core.Web.Tests.Search.Providers;

/// <summary>
/// WebSearch through SearXNG, the search engine we run ourselves for development, tests and benchmarks (ADR 0023).
/// The engines SearXNG couldn't reach come back named, so a search where none answered says why, engine by engine.
/// </summary>
public class SearxngSearchProviderTests
{
    /// <summary>Where these tests pretend SearXNG runs.</summary>
    private static readonly Uri Base = new("http://puls-searxng:8080");

    /// <summary>A SearXNG answer with results, one without an address, and two engines that didn't answer.</summary>
    private const string AnswerJson = """
                                      {"query":"beef mince","number_of_results":0,"results":[
                                        {"url":"https://www.checkers.co.za/product/beef-mince-500g","title":"Beef Mince 500g | Checkers","content":"Beef Mince 500g <b>R64.99</b>","engine":"bing","engines":["bing","brave"]},
                                        {"url":"https://www.pnp.co.za/beef-mince","title":"PnP Beef Mince","content":"","engine":"brave"},
                                        {"title":"No url","content":"x"},
                                        {"url":"https://example.org/third","title":"Third","content":"three"}
                                      ],"answers":[],"suggestions":[],
                                      "unresponsive_engines":[["google","CAPTCHA"],["duckduckgo","timeout"]]}
                                      """;

    /// <summary>A client whose every request is answered by <paramref name="respond"/>.</summary>
    private static HttpClient Http(Func<HttpRequestMessage, HttpResponseMessage> respond) =>
        new(new StubHandler(respond));

    /// <summary>A JSON answer with this status.</summary>
    private static HttpResponseMessage Json(string json, HttpStatusCode status = HttpStatusCode.OK) =>
        new(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") };

    /// <summary>A search is one GET, the site written into the query, asking for JSON within the time range.</summary>
    [Test]
    public void TheRequest_IsOneGet_WithTheSiteInTheQuery_JsonAndTheTimeRange()
    {
        var uri = SearxngSearchProvider.RequestUri(Base,
            new WebSearchQuery("beef mince", 5, "checkers.co.za", SearchRecency.Month));

        var query = HttpUtility.ParseQueryString(uri.Query);
        Assert.That((uri.GetLeftPart(UriPartial.Path), query["q"], query["format"], query["time_range"]),
            Is.EqualTo(("http://puls-searxng:8080/search", "beef mince site:checkers.co.za", "json", "month")));
    }

    /// <summary>With no site or recency, the query is the text alone and no time range is sent.</summary>
    [Test]
    public void WithoutSiteOrRecency_TheQueryIsTheText_AndNoTimeRange()
    {
        var uri = SearxngSearchProvider.RequestUri(Base, new WebSearchQuery("prime lending rate", 5));

        var query = HttpUtility.ParseQueryString(uri.Query);
        Assert.That((query["q"], query["time_range"]), Is.EqualTo(("prime lending rate", (string?)null)));
    }

    /// <summary>A SearXNG served under a path is searched there.</summary>
    [Test]
    public void ASearxngUnderAPath_IsSearchedThere() =>
        Assert.That(
            SearxngSearchProvider.RequestUri(new Uri("http://host:8888/searxng/"), new WebSearchQuery("x", 1))
                .GetLeftPart(UriPartial.Path),
            Is.EqualTo("http://host:8888/searxng/search"));

    /// <summary>The results come back cleaned, no more than asked for, without the ones that have no address.</summary>
    [Test]
    public void TheResults_ComeBackCleaned_UpToMaxResults_WithoutTheOnesWithNoUrl()
    {
        var answer = SearxngSearchProvider.Parse(AnswerJson, 2);

        Assert.Multiple(() =>
        {
            Assert.That(answer.Results.Select(result => result.Url), Is.EqualTo(new[]
            {
                "https://www.checkers.co.za/product/beef-mince-500g", "https://www.pnp.co.za/beef-mince",
            }));
            Assert.That(answer.Results[0], Is.EqualTo(new WebSearchResult("Beef Mince 500g | Checkers",
                "https://www.checkers.co.za/product/beef-mince-500g", "Beef Mince 500g R64.99")));
        });
    }

    /// <summary>The engines that didn't answer are named, each with its reason.</summary>
    [Test]
    public void TheEnginesThatDidntAnswer_AreNamed_WithTheirReason() =>
        Assert.That(SearxngSearchProvider.Parse(AnswerJson, 5).SilentEngines,
            Is.EqualTo(new[] { "google: CAPTCHA", "duckduckgo: timeout" }));

    /// <summary>When no engine answered, the search fails, naming each engine and why.</summary>
    [Test]
    public void WhenNoEngineAnswered_TheSearchFails_NamingEachEngineAndWhy()
    {
        const string none = """
                            {"query":"x","results":[],
                             "unresponsive_engines":[["google","CAPTCHA"],["bing","Suspended: too many requests"]]}
                            """;

        Assert.That(() => SearxngSearchProvider.Parse(none, 5), Throws.TypeOf<WebSearchException>()
            .With.Message.Contains("google: CAPTCHA").And.Message.Contains("bing: Suspended: too many requests"));
    }

    /// <summary>No results while every engine answered is an empty search, not a failure.</summary>
    [Test]
    public void NoResults_WithEveryEngineAnswering_IsAnEmptySearch_NotAFailure()
    {
        var answer = SearxngSearchProvider.Parse("""{"query":"x","results":[],"unresponsive_engines":[]}""", 5);

        Assert.That((answer.Results, answer.SilentEngines),
            Is.EqualTo((Array.Empty<WebSearchResult>(), Array.Empty<string>())));
    }

    /// <summary>Over HTTP, a search sends its one GET and gives the results back.</summary>
    [Test]
    public async Task ASearch_GetsTheRequest_AndReturnsTheResults()
    {
        var handler = new StubHandler(_ => Json(AnswerJson));
        var searxng = new SearxngSearchProvider(Base, new HttpClient(handler));

        var results = await searxng.SearchAsync(new WebSearchQuery("beef mince", 3, "checkers.co.za"));

        var request = handler.Requests.Single();
        Assert.Multiple(() =>
        {
            Assert.That((searxng.Name, results.Count, request.Method), Is.EqualTo(("SearXNG", 3, HttpMethod.Get)));
            Assert.That(request.Url, Does.StartWith("http://puls-searxng:8080/search?"));
        });
    }

    /// <summary>
    /// A 403 says JSON is off in SearXNG's settings, since SearXNG refuses JSON until its settings.yml lists it.
    /// </summary>
    [Test]
    public void A403_SaysJsonIsOffInSearxngsSettings()
    {
        var searxng = new SearxngSearchProvider(Base, Http(_ => new HttpResponseMessage(HttpStatusCode.Forbidden)));

        Assert.That(() => searxng.SearchAsync(new WebSearchQuery("x", 1)),
            Throws.TypeOf<WebSearchException>().With.Message.Contains("settings.yml").And.Message.Contains("json"));
    }

    /// <summary>Another HTTP error says its status.</summary>
    [Test]
    public void AnotherHttpError_SaysItsStatus()
    {
        var searxng = new SearxngSearchProvider(Base,
            Http(_ => new HttpResponseMessage(HttpStatusCode.BadGateway) { ReasonPhrase = "Bad Gateway" }));

        Assert.That(() => searxng.SearchAsync(new WebSearchQuery("x", 1)),
            Throws.TypeOf<WebSearchException>().With.Message.Contains("502"));
    }

    /// <summary>
    /// SearXNG is picked when it is named, or when it is the first set up: a Tavily key still comes first, so the
    /// sold endpoint keeps the licensed search even where SearXNG runs too.
    /// </summary>
    [TestCase(WebSearchProviderKind.Searxng, "http://puls-searxng:8080", null, typeof(SearxngSearchProvider))]
    [TestCase(WebSearchProviderKind.Searxng, "http://puls-searxng:8080", "tvly-key", typeof(SearxngSearchProvider))]
    [TestCase(WebSearchProviderKind.Searxng, null, null, typeof(UnavailableSearchProvider))]
    [TestCase(null, "http://puls-searxng:8080", null, typeof(SearxngSearchProvider))]
    [TestCase(null, "http://puls-searxng:8080", "tvly-key", typeof(TavilySearchProvider))]
    [TestCase(null, null, null, typeof(DuckDuckGoSearchProvider))]
    public void TheFactory_PicksSearxng_NamedOrWhenItsTheFirstConfigured(WebSearchProviderKind? provider,
        string? url, string? tavilyKey, Type expected)
    {
        var options = new AgentOptions
        {
            WebSearchProvider = provider,
            SearxngUrl = url,
            TavilyApiKey = tavilyKey
        };

        Assert.That(WebSearchProviderFactory.Create(options), Is.TypeOf(expected));
    }

    /// <summary>Google still comes before SearXNG when its keys are set.</summary>
    [Test]
    public void Google_StillComesBeforeSearxng_WhenItsKeysAreSet()
    {
        var options = new AgentOptions
        {
            SearxngUrl = "http://puls-searxng:8080",
            GoogleSearchApiKey = "key",
            GoogleSearchEngineId = "cx",
        };

        Assert.That(WebSearchProviderFactory.Create(options), Is.TypeOf<GoogleSearchProvider>());
    }

    /// <summary>SearXNG named without its address says, on the first search, what to set.</summary>
    [Test]
    public void NamedWithoutItsUrl_TheFirstSearchSaysWhatToSet()
    {
        var named = new AgentOptions { WebSearchProvider = WebSearchProviderKind.Searxng };
        var missing = WebSearchProviderFactory.Create(named);

        Assert.That(() => missing.SearchAsync(new WebSearchQuery("x", 1)),
            Throws.TypeOf<WebSearchException>().With.Message.Contains("Agent:SearxngUrl"));
    }
}
