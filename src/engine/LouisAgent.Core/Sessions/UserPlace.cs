namespace LouisAgent.Core.Sessions;

/// <summary>
/// Where the user is, as they chose to share it: the place they set and their time zone, for one turn. The clock
/// tells the time in that zone, and an agent asked passes it on to the next.
/// </summary>
/// <param name="Location">The user's place, e.g. "Pretoria, Gauteng, Suid-Afrika"; null when not shared.</param>
/// <param name="TimeZone">An IANA time zone (Europe/London); null for the host's own (Agent:HostTimeZone).</param>
public sealed record UserPlace(string? Location, string? TimeZone)
{
    private static readonly AsyncLocal<UserPlace?> CurrentPlace = new();

    /// <summary>The user's place in this flow, if a host set one.</summary>
    public static UserPlace? Current => CurrentPlace.Value;

    /// <summary>Makes <paramref name="place"/> this flow's place until the result is disposed.</summary>
    public static IDisposable Use(UserPlace? place)
    {
        var previous = CurrentPlace.Value;
        CurrentPlace.Value = place;
        return new Restore(previous);
    }

    /// <summary>The time zone named by <paramref name="id"/>, or null when this system doesn't know it.</summary>
    public static TimeZoneInfo? FindTimeZone(string? id)
    {
        if (string.IsNullOrWhiteSpace(id)) return null;
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById(id);
        }
        catch (Exception ex) when (ex is TimeZoneNotFoundException or InvalidTimeZoneException)
        {
            return null;
        }
    }

    /// <summary>Puts the flow's earlier place back when a <see cref="Use"/> ends.</summary>
    private sealed class Restore(UserPlace? previous) : IDisposable
    {
        /// <summary>The earlier place is this flow's again.</summary>
        public void Dispose() => CurrentPlace.Value = previous;
    }
}
