using LouisAgent.Abstractions.Measures;

namespace LouisAgent.Abstractions.Web.Fetching;

/// <summary>Fetches a web page for a tool, with the engine's guards around every request.</summary>
/// <remarks>
/// Separated Interface: the engine holds the guards (no internal addresses, robots.txt on every fetch, recordings for
/// replay), so a pack gets them by asking for a fetcher and can't leave them out.
/// </remarks>
public interface IPageFetcher
{
    /// <summary>The most a page this fetcher reads may weigh; a larger one is refused.</summary>
    ByteSize LargestPage { get; }

    /// <summary>
    /// Refuses an internal address before anything is sent, to the page or to a service that renders it.
    /// </summary>
    Task EnsurePublicAsync(Uri uri);

    /// <summary>Gets the page, checking every redirect, and says where it ended up.</summary>
    Task<(HttpResponseMessage Response, Uri FinalUri)> GetFollowingRedirectsAsync(Uri uri,
        CancellationToken cancellationToken = default);
}
