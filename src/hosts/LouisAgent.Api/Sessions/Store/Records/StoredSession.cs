using LouisAgent.Api.Sessions.Opening;

namespace LouisAgent.Api.Sessions.Store.Records;

/// <summary>
/// How a chat opened, as the store keeps it: its id, the request it opened with, and when. A resumed chat is opened
/// again from this request, the same way it was opened the first time.
/// </summary>
/// <param name="Id">The chat's id, <c>sess_…</c>.</param>
/// <param name="Opening">
/// What the chat was asked to open with: its toolsets, identity, role, place and the rest.
/// </param>
/// <param name="OpenedAt">When it opened, in UTC.</param>
/// <param name="SystemPrompt">
/// The system prompt it opened with, which a resumed chat sends again: today's may have changed since, and the model
/// checks its earlier thinking against the one it was sent.
/// </param>
/// <param name="AdmittedAs">
/// The identity the open door opened it as, for a visitor's chat, so the door lets it in again after a restart; none
/// for a chat opened with the key, which still needs the key.
/// </param>
/// <param name="VisitorKey">
/// The stable key of the visitor the door let in, a keyed hash of their address with no date and never the address,
/// so a chat read back after a restart counts toward the visitor who opened it; none for any other chat.
/// </param>
internal sealed record StoredSession(
    string Id,
    SessionRequest Opening,
    DateTimeOffset OpenedAt,
    string SystemPrompt,
    string? AdmittedAs = null,
    string? VisitorKey = null)
{
    /// <summary>The part the store holds in words that don't read back, so the chat can't open again.</summary>
    public UnreadableStored? Unreadable { get; init; }
}
