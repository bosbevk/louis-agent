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

    /// <summary>Makes an answer's or a grant's check and change one step (FX273).</summary>
    private readonly Lock _answering = new();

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
    public Task<BudgetAsk?> TryAnswerAsync(string session, string budgetId, BudgetAskAnswer answer,
        CancellationToken cancellationToken = default)
    {
        // The check and the change are one step under the lock, as MongoDB's conditional update is one write.
        lock (_answering)
        {
            if (_asks.GetValueOrDefault((session, budgetId)) is not { Answer: BudgetAskAnswer.Waiting } waiting)
                return Task.FromResult<BudgetAsk?>(null);

            var answered = waiting with
            {
                Answer = answer,
                Grants = waiting.Grants + (answer == BudgetAskAnswer.Approved ? 1 : 0)
            };
            _asks[(session, budgetId)] = answered;
            return Task.FromResult<BudgetAsk?>(answered);
        }
    }

    /// <inheritdoc/>
    public Task<bool> TryGrantAsync(string session, string budgetId, int grantsSeen, DateTimeOffset at,
        CancellationToken cancellationToken = default)
    {
        lock (_answering)
        {
            int grants = _asks.GetValueOrDefault((session, budgetId))?.Grants ?? 0;
            if (grants != grantsSeen) return Task.FromResult(false);

            _asks[(session, budgetId)] = new BudgetAsk(session, budgetId, BudgetAskAnswer.Approved, grants + 1, at);
            return Task.FromResult(true);
        }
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
