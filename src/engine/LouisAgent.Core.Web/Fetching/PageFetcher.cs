using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Sessions.Replay;
using System.Net;
using LouisAgent.Abstractions.Measures;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Abstractions.Web.Fetching;
using LouisAgent.Core.Guardrails.Network;
using LouisAgent.Core.Web.Replay;
using LouisAgent.Core.Web.Robots;
using LouisAgent.Core.Sessions.Replay.Store;
using LouisAgent.Core.Web.Abstractions.Fetching;
using LouisAgent.Core.Web.Abstractions.Messages;
using LouisAgent.Core.Web.Abstractions.Messages.Holes.Redirects;

namespace LouisAgent.Core.Web.Fetching;

/// <summary>
/// The guarded client the web tools fetch pages with: it refuses private, loopback and link-local addresses through
/// <see cref="SsrfGuard"/>, the one rule in one place, on every redirect hop and again at connect time, so the agent
/// cannot be used to reach internal services. It follows only the host's redirects and reads only the host's page
/// size. One per toolset, shared by the tools that fetch. It is also where fetches are recorded and replayed: given a
/// store, its handler is a
/// <see cref="RecordedFetchHandler"/> outside the guard's, and a replay skips the per-hop DNS check, because nothing
/// leaves the process then (<see cref="EnsurePublicAsync"/>, the renderer's check, stays). Given a
/// <see cref="RobotsPolicy"/> (ADR 0068) it also obeys the site's robots.txt on every hop and the page's own no-AI
/// signals on the answer.
/// </summary>
public sealed class PageFetcher : IPageFetcher
{
    /// <summary>What every request tells the site it is.</summary>
    private const string UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) louis-agent/1.0";

    /// <summary>
    /// The host's web limits: how long a request may take, the redirects one fetch follows and the most a page may
    /// weigh.
    /// </summary>
    private readonly WebLimits _limits;

    private readonly HttpClient _http;
    private readonly Func<string, CancellationToken, Task<IPAddress[]>> _resolve;
    private readonly ReplayStore? _replay;
    private readonly RobotsPolicy? _robots;

    /// <param name="limits">The host's web limits, which every fetch keeps to.</param>
    /// <param name="handler">Test seam; production uses a handler that re-checks the address at connect time.</param>
    /// <param name="resolve">Test seam for DNS resolution.</param>
    /// <param name="replay">The process's store of recorded web answers, or null where none is kept.</param>
    /// <param name="robots">
    /// The policy every hop and every answer is checked against, or null for none. The fetcher that reads robots.txt
    /// for the policy is built without one.
    /// </param>
    public PageFetcher(WebLimits limits, HttpMessageHandler? handler = null,
        Func<string, CancellationToken, Task<IPAddress[]>>? resolve = null,
        ReplayStore? replay = null, RobotsPolicy? robots = null)
    {
        _limits = limits;
        _resolve = resolve ?? ((host, ct) => Dns.GetHostAddressesAsync(host, ct));
        _replay = replay;
        _robots = robots;

        // With a store, the recorder sits outside the guard and reads no more of a body than the fetcher would.
        var inner = handler ?? SsrfGuard.CreateGuardedHandler();
        var recorded = replay is null
            ? inner
            : new RecordedFetchHandler(replay, limits) { InnerHandler = inner };
        _http = new HttpClient(recorded, disposeHandler: true)
        {
            Timeout = limits.FetchTimeout,
            MaxResponseContentBufferSize = limits.PageBytes
        };
        _http.DefaultRequestHeaders.UserAgent.ParseAdd(UserAgent);
    }

    /// <summary>The most a page this fetcher reads may weigh, the host's.</summary>
    public ByteSize LargestPage => new(_limits.PageBytes);

    /// <summary>
    /// A replay answers from the store and sends nothing, so the hop's address needs no lookup.
    /// </summary>
    private bool Replaying => _replay is not null && ReplayTrial.Current is { Replaying: true };

    /// <summary>
    /// Refuses an internal address before anything is sent (to the page, or to a third party that renders it).
    /// </summary>
    public Task EnsurePublicAsync(Uri uri) => SsrfGuard.EnsurePublicHostAsync(uri, _resolve);

    /// <summary>
    /// Follows up to the host's redirects, checking every hop's address before requesting it, and,
    /// with a robots policy, every hop's path against the site's robots.txt and the final answer against its own
    /// no-AI signals. A refusal throws as the address guard does, so the tools report it the same way.
    /// </summary>
    public async Task<(HttpResponseMessage Response, Uri FinalUri)> GetFollowingRedirectsAsync(Uri uri,
        CancellationToken cancellationToken = default)
    {
        for (int hop = 0; ; hop++)
        {
            if (!Replaying) await SsrfGuard.EnsurePublicHostAsync(uri, _resolve);
            await RefuseIfRobotsDisallowAsync(uri);
            var response = await _http.SendAsync(new HttpRequestMessage(HttpMethod.Get, uri), cancellationToken);
            if ((int)response.StatusCode is < 300 or >= 400 || response.Headers.Location is null)
            {
                await RefuseIfPageSaysNoAsync(response, uri);
                return (response, uri);
            }

            response.Dispose();
            if (hop == _limits.Redirects)
            {
                var tooMany = new FetchTooManyRedirectsHoles(_limits.Redirects);
                throw new HttpRequestException(MessageText.Format(WebToolMessage.FetchTooManyRedirects, tooMany));
            }

            var next = response.Headers.Location.IsAbsoluteUri
                ? response.Headers.Location
                : new Uri(uri, response.Headers.Location);
            if (next.Scheme is not ("http" or "https"))
            {
                var scheme = new FetchRedirectSchemeHoles(next.Scheme);
                throw new BlockedAddressException(MessageText.Format(WebToolMessage.FetchRedirectScheme, scheme));
            }

            uri = next;
        }
    }

    /// <summary>
    /// Stops before anything is sent if the site's robots.txt says this address is not ours to read, or can't be read.
    /// </summary>
    private async Task RefuseIfRobotsDisallowAsync(Uri uri)
    {
        if (_robots is null) return;

        if (await _robots.RefusalAsync(uri) is { } refusal) throw new BlockedAddressException(refusal);
    }

    /// <summary>
    /// Stops if the page that answered says no to AI readers in a header or its meta tag. A web page's body is read
    /// into memory here (it is capped), so whoever asked can still read it after.
    /// </summary>
    private async Task RefuseIfPageSaysNoAsync(HttpResponseMessage response, Uri uri)
    {
        if (_robots is null) return;

        var headers = response.Headers.Concat(response.Content.Headers)
            .ToDictionary(h => h.Key, h => string.Join(", ", h.Value), StringComparer.OrdinalIgnoreCase);
        string? html = await HtmlBodyAsync(response);
        if (_robots.PageRefusal(uri, headers, html) is not { } refusal) return;

        response.Dispose();
        throw new BlockedAddressException(refusal);
    }

    /// <summary>The answer's body when it is a web page, else null (an image or a PDF has no meta tag).</summary>
    private async Task<string?> HtmlBodyAsync(HttpResponseMessage response)
    {
        if (response.Content.Headers.ContentType?.MediaType is not ("text/html" or "application/xhtml+xml"))
            return null;

        await response.Content.LoadIntoBufferAsync(LargestPage.Bytes);
        return await response.Content.ReadAsStringAsync();
    }
}
