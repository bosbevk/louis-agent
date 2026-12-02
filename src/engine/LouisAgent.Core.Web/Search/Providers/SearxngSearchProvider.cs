using LouisAgent.Core.Web.Messages.Holes.Search;
using LouisAgent.Choices;
using LouisAgent.Core.Web.Fetching;
using System.Net;
using System.Text.Json;
using LouisAgent.Abstractions.Logging;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Abstractions.Web.Messages;
using LouisAgent.Abstractions.Web.Messages.Holes.Searxng;
using LouisAgent.Abstractions.Web.Reading;
using LouisAgent.Abstractions.Web.Search;
using LouisAgent.Core.Logging;
using LouisAgent.Core.Messages;
using Microsoft.Extensions.Logging;
using LouisAgent.Core.Web;
using LouisAgent.Core.Web.Search;
using LouisAgent.Core.Web.Messages;

namespace LouisAgent.Core.Web.Search.Providers;

/// <summary>
/// Searches through SearXNG, the metasearch we run ourselves for development, tests and benchmarks; the sold
/// endpoint keeps a licensed API, since the engines SearXNG asks don't license their results (ADR 0023). When none
/// of its engines answered the search fails with each one's reason, and when some did the others are logged.
/// </summary>
/// <seealso href="https://docs.searxng.org/dev/search_api.html">SearXNG's search API</seealso>
public sealed class SearxngSearchProvider(Uri baseUrl, HttpClient? http = null) : IWebSearchProvider
{
    /// <summary>How long a search may take before it is given up.</summary>
    private const int TimeoutSeconds = 30;

    private static readonly ILogger Log = AgentLogging.For<SearxngSearchProvider>();

    private readonly HttpClient _http = http ?? new HttpClient { Timeout = TimeSpan.FromSeconds(TimeoutSeconds) };

    /// <summary>This is the SearXNG one.</summary>
    public string Name => "SearXNG";

    /// <summary>
    /// The results for the query; a SearXNG with JSON switched off, or one that fails, says so in the exception.
    /// </summary>
    public async Task<IReadOnlyList<WebSearchResult>> SearchAsync(WebSearchQuery query,
        CancellationToken cancellationToken = default)
    {
        var uri = RequestUri(baseUrl, query);
        using var response = await _http.GetAsync(uri, cancellationToken);
        string json = await response.Content.ReadAsStringAsync(cancellationToken);

        if (response.StatusCode == HttpStatusCode.Forbidden)
        {
            var jsonOff = new SearxngJsonOffHoles(baseUrl.ToString());
            throw new WebSearchException(MessageText.Format(WebToolMessage.SearxngJsonOff, jsonOff));
        }

        if (!response.IsSuccessStatusCode)
        {
            var failed = new SearxngFailedHoles((int)response.StatusCode, response.ReasonPhrase ?? "");
            throw new WebSearchException(MessageText.Format(WebToolMessage.SearxngFailed, failed));
        }

        var answer = Parse(json, query.MaxResults);
        if (answer.SilentEngines.Count > 0)
        {
            var silent = new SearxngEnginesSilentHoles(string.Join("; ", answer.SilentEngines));
            Log.Log(LogLevel.Warning, WebLogMessage.SearxngEnginesSilent, silent);
        }

        return answer.Results;
    }

    /// <summary>
    /// The search URL under SearXNG's own address, which may carry a path (<c>/searxng/</c>): a site goes into the
    /// query as <c>site:</c>, and a recency becomes SearXNG's own <c>time_range</c>.
    /// </summary>
    internal static Uri RequestUri(Uri baseUrl, WebSearchQuery query)
    {
        string text = string.IsNullOrWhiteSpace(query.Site) ? query.Text : $"{query.Text} site:{query.Site.Trim()}";
        var parameters = new List<string>
        {
            $"q={Uri.EscapeDataString(text)}",
            "format=json"
        };
        if (query.Recency is { } recency) parameters.Add($"time_range={recency.Wire()}");
        string root = baseUrl.ToString().TrimEnd('/');
        return new Uri($"{root}/search?{string.Join("&", parameters)}");
    }

    /// <summary>
    /// The results, cleaned and cut to <paramref name="maxResults"/>, and the engines that didn't answer.
    /// </summary>
    internal static SearxngAnswer Parse(string json, int maxResults)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        var results = root.TryGetProperty("results", out var items) && items.ValueKind == JsonValueKind.Array
            ? items.EnumerateArray()
                .Select(r => new WebSearchResult(
                    HtmlText.CleanInline(r.TryGetProperty("title", out var t) ? t.GetString() : ""),
                    r.TryGetProperty("url", out var u) ? u.GetString() ?? "" : "",
                    HtmlText.CleanInline(r.TryGetProperty("content", out var c) ? c.GetString() : "")))
                .Where(r => r.Url.Length > 0)
                .Take(maxResults)
                .ToList()
            : [];

        // Each silent engine is [name, reason].
        var silent = root.TryGetProperty("unresponsive_engines", out var engines) &&
                     engines.ValueKind == JsonValueKind.Array
            ? engines.EnumerateArray()
                .Where(e => e.ValueKind == JsonValueKind.Array && e.GetArrayLength() > 0)
                .Select(e =>
                    e.GetArrayLength() > 1 ? $"{e[0].GetString()}: {e[1].GetString()}" : e[0].GetString() ?? "?")
                .ToList()
            : [];

        if (results.Count == 0 && silent.Count > 0)
        {
            var noneAnswered = new SearxngNoEngineAnsweredHoles(string.Join("; ", silent));
            throw new WebSearchException(MessageText.Format(WebToolMessage.SearxngNoEngineAnswered, noneAnswered));
        }

        return new SearxngAnswer(results, silent);
    }
}
