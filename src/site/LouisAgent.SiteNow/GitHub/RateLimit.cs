using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Net;

namespace LouisAgent.SiteNow.GitHub;

/// <summary>
/// A rate limit GitHub says is spent, and when it resets. Until then a call would only be refused again.
/// </summary>
/// <remarks>
/// GitHub refuses with a 403 or a 429 when the hour's calls are spent, says so with <c>x-ratelimit-remaining: 0</c>,
/// and gives the reset in <c>x-ratelimit-reset</c>, in seconds since the epoch in UTC. A refusal that doesn't say
/// both isn't a spent limit, and is a plain failure.
/// </remarks>
/// <seealso href="https://docs.github.com/en/rest/using-the-rest-api/rate-limits-for-the-rest-api">GitHub's REST API: rate limits</seealso>
public sealed record RateLimit(DateTimeOffset ResetAt)
{
    /// <summary>The headers that say how many calls are left and when the limit resets.</summary>
    private const string RemainingHeader = "x-ratelimit-remaining";

    private const string ResetHeader = "x-ratelimit-reset";

    /// <summary>What the remaining header says when no call is left.</summary>
    private const string NoneLeft = "0";

    /// <summary>The answers GitHub refuses with when the limit is spent.</summary>
    private static readonly HttpStatusCode[] Refusals = [HttpStatusCode.Forbidden, HttpStatusCode.TooManyRequests];

    /// <summary>Reads a spent limit from GitHub's answer, when the answer is one.</summary>
    public static bool TryRead(HttpResponseMessage response, [NotNullWhen(true)] out RateLimit? limit)
    {
        limit = null;
        if (!Refusals.Contains(response.StatusCode)) return false;
        if (Header(response, RemainingHeader) != NoneLeft) return false;
        if (!long.TryParse(Header(response, ResetHeader), NumberStyles.None, CultureInfo.InvariantCulture,
                out long resetSeconds)) return false;

        limit = new RateLimit(DateTimeOffset.FromUnixTimeSeconds(resetSeconds));
        return true;
    }

    /// <summary>A header's first value, or none when the answer doesn't have it.</summary>
    private static string? Header(HttpResponseMessage response, string name) =>
        response.Headers.TryGetValues(name, out var values) ? values.FirstOrDefault() : null;
}
