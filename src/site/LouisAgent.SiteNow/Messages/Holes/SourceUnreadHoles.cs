using System.Globalization;

namespace LouisAgent.SiteNow.Messages.Holes;

/// <summary>The holes for a failed project source read, its next retry time and reason.</summary>
public sealed record SourceUnreadHoles(string AskAgainAt, string Reason)
{
    private const string UtcFormat = "yyyy-MM-ddTHH:mm:ssZ";

    public static SourceUnreadHoles Of(DateTimeOffset askAgainAt, Exception failure) =>
        new(askAgainAt.UtcDateTime.ToString(UtcFormat, CultureInfo.InvariantCulture), failure.Message);
}
