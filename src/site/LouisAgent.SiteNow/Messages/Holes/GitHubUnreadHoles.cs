using System.Globalization;

namespace LouisAgent.SiteNow.Messages.Holes;

/// <summary>
/// The holes of <see cref="NowLogMessage.GitHubUnread"/>: when GitHub is asked again, and why it failed.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0046-dates-are-utc.md">ADR 0046: dates are UTC</seealso>
public sealed record GitHubUnreadHoles(string AskAgainAt, string Reason)
{
    /// <summary>How the log writes a moment: ISO 8601 in UTC.</summary>
    private const string UtcFormat = "yyyy-MM-ddTHH:mm:ssZ";

    /// <summary>The holes for a failure, its moment written in UTC whatever offset it came with.</summary>
    public static GitHubUnreadHoles Of(DateTimeOffset askAgainAt, Exception failure) =>
        new(askAgainAt.UtcDateTime.ToString(UtcFormat, CultureInfo.InvariantCulture), failure.Message);
}
