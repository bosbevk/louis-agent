using System.Net;
using LouisAgent.Abstractions.Messages;
using LouisAgent.SiteNow.Messages;

namespace LouisAgent.SiteNow.GitHub;

/// <summary>
/// GitHub refused a call because the rate limit is spent. It carries when the limit resets, so the cache waits until
/// then before asking again.
/// </summary>
/// <remarks>
/// It is an <see cref="HttpRequestException"/>, since a refused call is a failed request, so whoever catches failed
/// requests catches this one too, and only the cache asks for the reset.
/// </remarks>
public sealed class GitHubLimitedException(RateLimit limit, HttpStatusCode refusal)
    : HttpRequestException(MessageText.Format(NowErrorMessage.RateLimitSpent), null, refusal)
{
    /// <summary>The spent limit, with when it resets.</summary>
    public RateLimit Limit { get; } = limit;
}
