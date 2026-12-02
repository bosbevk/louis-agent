using LouisAgent.Abstractions.Measures;
using LouisAgent.Abstractions.Web.Fetching;

namespace LouisAgent.Core.Web.Abstractions.Fetching;

/// <summary>A fetcher on a host with no web access: every fetch fails with the reason, so the tool says why.</summary>
/// <remarks>Null Object, as <c>UnavailablePageRenderer</c> is for the renderer.</remarks>
/// <param name="reason">Why nothing can be fetched.</param>
/// <param name="largestPage">The host's page size, which a tool's description states though nothing is read.</param>
public sealed class UnavailablePageFetcher(string reason, ByteSize largestPage) : IPageFetcher
{
    /// <summary>The host's page size: nothing is read, but a tool's description still states one.</summary>
    public ByteSize LargestPage => largestPage;

    /// <summary>Fails with the reason: there is nothing to check an address against.</summary>
    public Task EnsurePublicAsync(Uri uri) => throw new BlockedAddressException(reason);

    /// <summary>Fails with the reason: nothing is fetched.</summary>
    public Task<(HttpResponseMessage Response, Uri FinalUri)> GetFollowingRedirectsAsync(Uri uri,
        CancellationToken cancellationToken = default) => throw new BlockedAddressException(reason);
}
