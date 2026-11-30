using Microsoft.Extensions.AI;

namespace LouisAgent.Api.Sessions.Store;

/// <summary>
/// How one turn is saved when it ends: where its messages start in the chat's history, taken before the turn runs, and
/// the text attachments sent with it. Whatever the turn added, a finished one or a failed one, is appended to the store
/// whole, and a turn that added nothing, such as a user's command, appends nothing. The person's answers to the chat's
/// requests for approval are kept first, as a turn of their own, before any call they approve runs.
/// </summary>
/// <param name="Store">The store the chat is kept in.</param>
/// <param name="HistoryFrom">The history's length before the turn: its messages are everything after it.</param>
/// <param name="Attachments">The text attachments sent with the turn's message, by name.</param>
internal sealed record TurnSave(ISessionStore Store, int HistoryFrom, IReadOnlyDictionary<string, string> Attachments)
{
    /// <summary>Appends what the turn added to the chat's history, under the turn's number.</summary>
    public async Task AppendAsync(AgentSession session, CancellationToken cancellationToken = default)
    {
        var added = session.Conversation.Messages.Skip(HistoryFrom).ToList();
        if (added.Count == 0) return;

        var turn = new StoredTurn(session.Turns, DateTimeOffset.UtcNow, added, Attachments,
            session.Conversation.ToolsFingerprint);
        await Store.AppendTurnAsync(session.Id, turn, cancellationToken);
    }

    /// <summary>
    /// Keeps the person's answers as a turn of their own, under the turn's number, before they join the chat and any
    /// call they approve runs, and gives the save of what the turn adds after them, under the next number.
    /// </summary>
    public async Task<TurnSave> KeepAnswersFirstAsync(AgentSession session, ChatMessage answers,
        CancellationToken cancellationToken = default)
    {
        var kept = new StoredTurn(session.Turns, DateTimeOffset.UtcNow, [answers], Attachments,
            session.Conversation.ToolsFingerprint);
        await Store.AppendTurnAsync(session.Id, kept, cancellationToken);
        session.NumberNextTurn();
        return this with { HistoryFrom = HistoryFrom + 1 };
    }
}
