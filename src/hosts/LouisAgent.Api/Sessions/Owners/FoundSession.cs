namespace LouisAgent.Api.Sessions.Owners;

/// <summary>
/// What a caller gets who asks for a chat: its session, or, for a chat that is there but can't be opened right now,
/// why, in words this caller may read. With neither, there is no such chat for them.
/// </summary>
/// <param name="Session">The session; none when there is no such chat, or it can't be opened right now.</param>
/// <param name="WhyNotNow">Why a chat that is there can't be opened right now; none for any other answer.</param>
internal sealed record FoundSession(AgentSession? Session, string? WhyNotNow = null)
{
    /// <summary>No such chat for this caller.</summary>
    public static readonly FoundSession None = new(Session: null);
}
