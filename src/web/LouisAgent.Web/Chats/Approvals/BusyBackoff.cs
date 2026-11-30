namespace LouisAgent.Web.Chats.Approvals;

/// <summary>
/// How long the chat waits before it asks the API again where its requests stand, while a turn keeps the API busy: a
/// second, then twice as long each time up to ten seconds, and never past two minutes.
/// </summary>
/// <remarks>
/// Exponential backoff, from Microsoft's Retry pattern. A busy API is a fault that passes once the turn ends, so
/// asking again soon is worth it, and asking less often as it lasts keeps a long turn from being asked every second.
/// </remarks>
public sealed record BusyBackoff(TimeSpan Wait)
{
    /// <summary>The longest wait between two asks.</summary>
    private static readonly TimeSpan Longest = TimeSpan.FromSeconds(10);

    /// <summary>How long the chat keeps asking before it leaves its cards as they are.</summary>
    public static TimeSpan GiveUpAfter { get; } = TimeSpan.FromMinutes(2);

    /// <summary>The wait after the first busy answer.</summary>
    public static BusyBackoff First { get; } = new(TimeSpan.FromSeconds(1));

    /// <summary>The wait after the next busy answer: twice this one, up to the longest.</summary>
    public BusyBackoff Next() => new(Wait * 2 < Longest ? Wait * 2 : Longest);
}
