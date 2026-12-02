using LouisAgent.Abstractions.Web.Choices;
using LouisAgent.Abstractions.Web.Search;
using LouisAgent.Core.Config;
using LouisAgent.Core.Web.Search;
using LouisAgent.Core.Web.Search.Providers;

namespace LouisAgent.Core.Web.Tests.Search;

/// <summary>
/// Which search engine the settings pick: the one named, or else the first that's set up, ending at keyless
/// DuckDuckGo.
/// </summary>
public class WebSearchProviderFactoryTests
{
    /// <summary>The engine follows the settings: the one named, otherwise the first that's set up.</summary>
    [TestCase(null, "tvly", null, null, WebSearchProviderKind.Tavily)]
    [TestCase(null, null, "g", "cx", WebSearchProviderKind.Google)]
    [TestCase(null, null, "g", null, WebSearchProviderKind.DuckDuckGo)]
    [TestCase(null, null, null, null, WebSearchProviderKind.DuckDuckGo)]
    [TestCase(WebSearchProviderKind.Google, "tvly", null, null, WebSearchProviderKind.Google)]
    [TestCase(WebSearchProviderKind.DuckDuckGo, "tvly", null, null, WebSearchProviderKind.DuckDuckGo)]
    [TestCase(WebSearchProviderKind.Searxng, null, null, null, WebSearchProviderKind.Searxng)]
    public void TheEngine_IsTheOneNamed_ElseTheFirstWhoseSettingsAreSet(WebSearchProviderKind? named,
        string? tavilyKey, string? googleKey, string? engineId, WebSearchProviderKind expected)
    {
        var options = new AgentOptions
        {
            WebSearchProvider = named,
            TavilyApiKey = tavilyKey,
            GoogleSearchApiKey = googleKey,
            GoogleSearchEngineId = engineId
        };

        Assert.That(WebSearchProviderFactory.Resolve(options), Is.EqualTo(expected));
    }

    /// <summary>With no key set but a SearXNG address, SearXNG is the one.</summary>
    [Test]
    public void SearxngUrl_IsTheFallback_WhenNoKeyIsSet() =>
        Assert.That(WebSearchProviderFactory.Resolve(new AgentOptions { SearxngUrl = "http://searxng:8080" }),
            Is.EqualTo(WebSearchProviderKind.Searxng));

    /// <summary>
    /// Says whether the engine you'd get is set up, and <c>Create</c> agrees: you get the "not set up" provider
    /// exactly when this says no.
    /// </summary>
    [TestCase(WebSearchProviderKind.Tavily, "tvly", null, null, null, true)]
    [TestCase(WebSearchProviderKind.Tavily, null, null, null, null, false)]
    [TestCase(WebSearchProviderKind.Google, null, "g", "cx", null, true)]
    [TestCase(WebSearchProviderKind.Google, null, "g", null, null, false)]
    [TestCase(WebSearchProviderKind.Google, null, null, "cx", null, false)]
    [TestCase(WebSearchProviderKind.Searxng, null, null, null, "http://searxng:8080", true)]
    [TestCase(WebSearchProviderKind.Searxng, null, null, null, null, false)]
    [TestCase(WebSearchProviderKind.Searxng, null, null, null, "not a url", false)]
    [TestCase(WebSearchProviderKind.DuckDuckGo, null, null, null, null, true)]
    [TestCase(null, null, null, null, null, true)]
    [TestCase(null, "tvly", null, null, null, true)]
    [TestCase(null, null, null, null, "http://searxng:8080", true)]
    public void IsReady_SaysWhetherTheSelectedEngineCanWork_AndCreateAgrees(WebSearchProviderKind? named,
        string? tavilyKey, string? googleKey, string? engineId, string? searxngUrl, bool expected)
    {
        var options = new AgentOptions
        {
            WebSearchProvider = named,
            TavilyApiKey = tavilyKey,
            GoogleSearchApiKey = googleKey,
            GoogleSearchEngineId = engineId,
            SearxngUrl = searxngUrl,
        };

        Assert.Multiple(() =>
        {
            Assert.That(WebSearchProviderFactory.IsReady(options), Is.EqualTo(expected));
            Assert.That(WebSearchProviderFactory.Create(options) is UnavailableSearchProvider, Is.EqualTo(!expected));
        });
    }
}
