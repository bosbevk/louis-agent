using LouisAgent.Api.Sessions.Owners;
using LouisAgent.Api.Endpoints.Routing;

namespace LouisAgent.Api.Sessions.Facts;

/// <summary>
/// Answers what may be known of a chat from the API's own sessions, without opening it, so a chat that can't open now
/// still has its facts; none for one that is gone. Its tags are the ones a turn of it would carry now, so the ask
/// routes look up the same budgets the turn is checked against.
/// </summary>
/// <remarks>The Facade behind <see cref="IChatFacts"/>: it hands out three facts, never the session.</remarks>
/// <param name="sessions">The API's sessions.</param>
/// <param name="door">The open door, which knows a visitor's tag for today.</param>
internal sealed class SessionChatFacts(AgentSessions sessions, OpenDoor door) : IChatFacts
{
    /// <inheritdoc/>
    public async Task<ChatFacts?> FindAsync(string session, SessionCaller caller,
        CancellationToken cancellationToken = default)
    {
        if (await sessions.FindTagsAsync(session, caller, cancellationToken) is not { } tags) return null;

        bool fromAVisitor = tags.Service == OpenDoor.LedgerService;
        return new ChatFacts(session, fromAVisitor, door.TagsForTurn(session, tags));
    }
}
