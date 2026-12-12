namespace LouisAgent.Api.Sessions.Owners;

/// <summary>
/// Who a chat answers to as it opens, and the secret a visitor's chat hands back once: a chat asked for from another
/// takes its parent's owner, so the visitor reaches it with the secret they hold; then the signed-in person who opens
/// it; then a visitor the door let in; else the key alone.
/// </summary>
/// <param name="Owner">Who the chat answers to besides the key.</param>
/// <param name="Secret">The visitor's secret, for the reply only; none for any other chat.</param>
internal sealed record OpeningOwner(ChatOwner Owner, string? Secret = null)
{
    /// <summary>
    /// The owner of a chat opened by this caller; none when it names a parent here that doesn't answer to them, which
    /// is refused as a chat that never was.
    /// </summary>
    /// <param name="sessions">Where the parent is found.</param>
    /// <param name="caller">Who is opening it.</param>
    /// <param name="parent">The chat it is asked for from, by its id, maybe with a call; none for a first.</param>
    /// <param name="opener">The signed-in person who opens it; none for anyone else.</param>
    /// <param name="visitor">Whether the door let a visitor open it.</param>
    /// <param name="cancellationToken">Stops reading the parent from the store.</param>
    public static async Task<OpeningOwner?> ForAsync(AgentSessions sessions, SessionCaller caller, string? parent,
        SessionOpener? opener, bool visitor, CancellationToken cancellationToken = default)
    {
        string? parentId = parent?.Split('#')[0];
        // The parent's owner is read without opening it, so one whose pair has left this host still hands it on. A
        // parent on another instance isn't here to ask: the chat answers to the key alone, as one it asks for does.
        var held = parentId is null ? null : await sessions.FindOwnerAsync(parentId, cancellationToken);
        if (held is not null && !held.AnswersTo(caller)) return null;
        if (held is not null) return new OpeningOwner(held);
        if (opener is not null) return new OpeningOwner(ChatOwner.Person(opener.UserId));
        if (!visitor) return new OpeningOwner(ChatOwner.KeyOnly);
        return new OpeningOwner(ChatOwner.Visitor(out string secret), secret);
    }
}
