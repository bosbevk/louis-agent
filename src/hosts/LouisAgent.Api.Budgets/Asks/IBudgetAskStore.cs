using LouisAgent.Api.Contracts.Budgets.Asks;

namespace LouisAgent.Api.Budgets.Asks;

/// <summary>
/// Where a host keeps the chats' asks to go on past an ask budget (F7.3), so a restart doesn't lose an ask or the
/// grants a chat was given: one ask per chat and budget, found by both, the waiting ones listed for the owner.
/// </summary>
/// <remarks>
/// Separated Interface with a Strategy per store, as <c>IBudgetStore</c>: in memory for tests and a host with no
/// database, MongoDB beside the budgets for production, picked by the same setting. Kept by chat beside the budgets
/// rather than inside the chat's own record, since the owner's list gathers asks from every chat and the session
/// store loads one chat by its id (Louis's "this chat, kept", F7.3's plan).
/// </remarks>
internal interface IBudgetAskStore
{
    /// <summary>The chat's ask on this budget; none when it never asked.</summary>
    Task<BudgetAsk?> FindAsync(string session, string budgetId, CancellationToken cancellationToken = default);

    /// <summary>Keeps an ask: a new chat and budget adds it, a kept one is changed to it.</summary>
    Task SaveAsync(BudgetAsk ask, CancellationToken cancellationToken = default);

    /// <summary>
    /// Answers the chat's ask, only while it waits, in one step (FX273), so of two answers at once one is kept; an
    /// approval gives one more grant. The ask as answered, or none when there was no waiting ask.
    /// </summary>
    Task<BudgetAsk?> TryAnswerAsync(string session, string budgetId, BudgetAskAnswer answer,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Gives the owner's own chat one more grant, only while its grants are the ones seen, in one step (FX273), so
    /// two taps at once give one; false when another was given first.
    /// </summary>
    Task<bool> TryGrantAsync(string session, string budgetId, int grantsSeen, DateTimeOffset at,
        CancellationToken cancellationToken = default);

    /// <summary>Every ask waiting for the owner, the oldest first.</summary>
    Task<IReadOnlyList<BudgetAsk>> WaitingAsync(CancellationToken cancellationToken = default);

    /// <summary>Forgets the chat's ask on this budget, once the chat is gone; one never kept is no error.</summary>
    Task DeleteAsync(string session, string budgetId, CancellationToken cancellationToken = default);
}
