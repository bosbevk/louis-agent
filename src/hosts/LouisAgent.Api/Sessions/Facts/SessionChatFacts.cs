using LouisAgent.Api.Endpoints.Routing;

namespace LouisAgent.Api.Sessions.Facts;

/// <summary>
/// Answers what may be known of a chat from the API's own sessions: one this instance holds, or one read back from
/// the store after a restart, as a message to it would be (F43.1); none for one that is gone. Its tags are the ones a
/// turn of it would carry now, a visitor's day worked out by the door (FX274), so the ask routes look up the same
/// budgets the turn is checked against.
/// </summary>
/// <remarks>The Facade behind <see cref="IChatFacts"/> (F7.3): it hands out three facts, never the session.</remarks>
/// <param name="sessions">The API's sessions.</param>
/// <param name="door">The open door, which knows a visitor's tag for today.</param>
internal sealed class SessionChatFacts(AgentSessions sessions, OpenDoor door) : IChatFacts
{
    /// <inheritdoc/>
    public async Task<ChatFacts?> FindAsync(string session, CancellationToken cancellationToken = default)
    {
        if (await sessions.GetAsync(session, cancellationToken) is not { } chat) return null;

        return new ChatFacts(chat.Id, chat.FromAVisitor, door.TagsForTurn(chat.Id, chat.Tags));
    }
}
