using System.Collections.Concurrent;
using LouisAgent.Api.Contracts.Budgets.Asks;

namespace LouisAgent.Api.Budgets.Asks;

/// <summary>
/// Keeps the chats' asks in this process's memory: what a test and a host with no database use. A restart forgets
/// them; MongoDB is the store that outlives one.
/// </summary>
/// <remarks>
/// One of the strategies behind <see cref="IBudgetAskStore" />. An ask is a record, kept under its chat and budget, so
/// a second save of the same pair takes the first one's place, as MongoDB's replace does.
/// </remarks>
internal sealed class InMemoryBudgetAskStore : IBudgetAskStore
{
    private readonly ConcurrentDictionary<(string Session, string BudgetId), BudgetAsk> _asks = new();

    /// <inheritdoc/>
    public Task<BudgetAsk?> FindAsync(string session, string budgetId, CancellationToken cancellationToken = default) =>
        Task.FromResult(_asks.GetValueOrDefault((session, budgetId)));

    /// <inheritdoc/>
    public Task SaveAsync(BudgetAsk ask, CancellationToken cancellationToken = default)
    {
        _asks[(ask.Session, ask.BudgetId)] = ask;
        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public Task<IReadOnlyList<BudgetAsk>> WaitingAsync(CancellationToken cancellationToken = default)
    {
        IReadOnlyList<BudgetAsk> waiting =
            [.. _asks.Values.Where(ask => ask.Answer == BudgetAskAnswer.Waiting).OrderBy(ask => ask.AskedAt)];
        return Task.FromResult(waiting);
    }

    /// <inheritdoc/>
    public Task DeleteAsync(string session, string budgetId, CancellationToken cancellationToken = default)
    {
        _asks.TryRemove((session, budgetId), out _);
        return Task.CompletedTask;
    }
}
