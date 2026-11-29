using LouisAgent.Api.Budgets.Asks;
using LouisAgent.Api.Budgets.Store;
using LouisAgent.Api.Contracts.Budgets;
using LouisAgent.Api.Contracts.Budgets.Asks;
using LouisAgent.Api.Contracts.Budgets.Replies;
using LouisAgent.Core.Usage.Budgets;
using LouisAgent.Core.Usage.Records;
using LouisAgent.Core.Usage.Sinks;

namespace LouisAgent.Api.Budgets.Check;

/// <summary>
/// What the admin's budgets say before each model request of a turn. For every budget that covers the turn, it reads
/// that budget's total so far, warns once at each threshold passed, and at the limit stops a stop or an ask budget's
/// request, or warns a last time for a warn budget and lets it go. The budgets are read from their store once and
/// kept, and read again whenever the admin saves or removes one.
/// </summary>
/// <remarks>
/// <para>
/// The engine's <see cref="IBudgetCheck"/>, answered here so the engine never knows whose budgets they are (ADR 0027).
/// It reads the running total, Louis's pick (F7.2) over reading the ledger at every request, so a check is a lookup;
/// and it keeps the budgets in memory, exact in the one process each site runs on Azure.
/// </para>
/// <para>
/// An ask budget stops at its limit as a stop budget does, and the chat waits there until the person who pays says to
/// go on (F7.3). That was Louis's pick over going on with a warning and over refusing to keep one: nothing is spent
/// past a limit an admin set without their yes.
/// </para>
/// </remarks>
/// <param name="store">Where the admin's budgets are kept.</param>
/// <param name="spending">
/// What the ledger has counted so far; none when the host keeps no ledger, and then nothing stops.
/// </param>
/// <param name="clock">What today is, in UTC.</param>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0027-engine-identities-and-packs.md">ADR 0027: engine, identities and packs</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0007-measure-every-request.md">ADR 0007: measure every request</seealso>
internal sealed class BudgetCheck(
    IBudgetStore store,
    SpendTally? spending,
    TimeProvider clock,
    IBudgetAskStore? asks = null) : IBudgetCheck
{
    private readonly WarningsGiven _given = new();
    private readonly BudgetsToday _today = new(clock.GetUtcNow());
    private readonly IBudgetAskStore _asks = asks ?? new InMemoryBudgetAskStore();
    private IReadOnlyList<Budget>? _budgets;

    /// <summary>
    /// Whether it counts what is spent: a host that keeps a usage ledger has a running total, and one that keeps none
    /// has nothing to add up, so its budgets stop nothing (FX275).
    /// </summary>
    public bool Counted => spending is not null;

    /// <summary>The budgets it obeys now, by id; none until it has first read them.</summary>
    public IReadOnlyList<Budget> InForce => _budgets ?? [];

    /// <summary>Every budget that covers the turn, asked in order of id; the first at its limit stops it.</summary>
    public async ValueTask<BudgetVerdict> BeforeAsync(UsageScope scope, CancellationToken cancellationToken)
    {
        if (spending is null) return BudgetVerdict.Go;

        var budgets = _budgets ?? await ReadAsync();
        var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
        var warnings = new List<BudgetWarning>();
        BudgetReached? stop = null;
        foreach (var budget in budgets)
        {
            if (BudgetTotal.For(budget, scope, today) is not { } total) continue;

            var spent = spending.Spent(total);
            warnings.AddRange(WarningsOf(budget, total, spent, today));
            if (stop is not null) continue;

            var limit = await LimitForAsync(budget, scope.Session, cancellationToken);
            if (!Stops(budget, spent, limit)) continue;

            bool asks = budget.Action == BudgetAction.Ask;
            stop = new BudgetReached(budget.Id, spent, limit, BudgetTotal.OpensAgain(budget.Scope, today), asks);
            // A visitor's chat asks the owner; the owner's own chat goes on at its own word, at the route.
            if (asks && scope.Session is { } chat && BudgetTotal.IsAVisitors(scope))
                await AskTheOwnerAsync(chat, budget.Id, cancellationToken);
        }

        // What each budget did is counted for the admin's page: each warning given, and the request it stopped.
        foreach (var warning in warnings) _today.Warned(warning.BudgetId, today);
        if (stop is not null) _today.Stopped(stop.BudgetId, today);
        return new BudgetVerdict(stop, warnings);
    }

    /// <summary>
    /// Since when today's counts were kept: the host's start, on the day it started; none when they cover the whole
    /// day.
    /// </summary>
    public DateTimeOffset? TodaySince() => _today.Since(DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime));

    /// <summary>Each budget that warned or stopped today, with how often, for the admin's page.</summary>
    public IReadOnlyList<BudgetToday> Today() => _today.Of(DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime));

    /// <summary>
    /// The ask budget that stops this chat now, by its id and the tags it was opened with: the first by id at its
    /// limit for the chat, as a turn's stop is picked (F7.3); none when no ask budget does.
    /// </summary>
    public async Task<Budget?> StoppingAskAsync(string session, UsageTags tags, CancellationToken cancellationToken)
    {
        if (spending is null) return null;

        var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
        foreach (var budget in await AskBudgetsAsync())
        {
            if (BudgetTotal.For(budget, session, tags, today) is not { } total) continue;
            if (spending.Spent(total) >= await LimitForAsync(budget, session, cancellationToken)) return budget;
        }

        return null;
    }

    /// <summary>
    /// What a chat has spent at a budget, by its id and the tags it was opened with, for the admin's list of asks;
    /// none when the budget is gone, doesn't cover the chat, or the host keeps no ledger.
    /// </summary>
    public async Task<decimal?> SpentByAsync(string budgetId, string session, UsageTags tags)
    {
        if (spending is null) return null;
        var budget = (_budgets ?? await ReadAsync()).FirstOrDefault(budget => budget.Id == budgetId);
        if (budget is null) return null;

        var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
        return BudgetTotal.For(budget, session, tags, today) is { } total ? spending.Spent(total) : null;
    }

    /// <summary>The budgets in force that ask to go on at their limit, in order of id.</summary>
    public async Task<IReadOnlyList<Budget>> AskBudgetsAsync() =>
        (_budgets ?? await ReadAsync()).Where(budget => budget.Action == BudgetAction.Ask).ToList();

    /// <summary>Reads the budgets from their store again, after the admin saved or removed one.</summary>
    public async Task ReloadAsync() => await ReadAsync();

    /// <summary>Reads the budgets from their store and keeps them.</summary>
    private async Task<IReadOnlyList<Budget>> ReadAsync()
    {
        var budgets = await store.ListAsync();
        _budgets = budgets;
        return budgets;
    }

    /// <summary>Whether this budget stops the request: a stop or an ask budget whose total is at its limit.</summary>
    private static bool Stops(Budget budget, decimal spent, decimal limit) =>
        budget.Action != BudgetAction.Warn && spent >= limit;

    /// <summary>
    /// The budget's limit for this chat: an ask budget's grows by one more of its limit for each grant the chat was
    /// given (F7.3, Louis's "the limit again"); any other's is the budget's own.
    /// </summary>
    private async Task<decimal> LimitForAsync(Budget budget, string? session, CancellationToken cancellationToken)
    {
        if (budget.Action != BudgetAction.Ask || session is not { } chat) return budget.LimitUsd;

        var ask = await _asks.FindAsync(chat, budget.Id, cancellationToken);
        return budget.LimitUsd * (1 + (ask?.Grants ?? 0));
    }

    /// <summary>
    /// Keeps a visitor's chat waiting on the owner at an ask budget: a first ask, or again after an approval was used
    /// up, its grants kept; one already waiting or refused is left as it is, so the owner is asked once.
    /// </summary>
    private async Task AskTheOwnerAsync(string chat, string budgetId, CancellationToken cancellationToken)
    {
        var kept = await _asks.FindAsync(chat, budgetId, cancellationToken);
        if (kept is { Answer: not BudgetAskAnswer.Approved }) return;

        var waiting = new BudgetAsk(chat, budgetId, BudgetAskAnswer.Waiting, kept?.Grants ?? 0, clock.GetUtcNow());
        await _asks.SaveAsync(waiting, cancellationToken);
    }

    /// <summary>
    /// The warnings this budget gives now, each threshold passed for the first time; a warn budget at its limit also
    /// warns at the whole limit, since it doesn't stop.
    /// </summary>
    private IEnumerable<BudgetWarning> WarningsOf(Budget budget, SpendKey total, decimal spent, DateOnly today)
    {
        var thresholds = budget.Action == BudgetAction.Warn ? budget.WarnAt.Append(1m) : budget.WarnAt;
        return thresholds
            .Where(fraction => spent >= fraction * budget.LimitUsd)
            .Order()
            .Where(fraction => _given.FirstTime(budget.Id, total, fraction, today))
            .Select(fraction => new BudgetWarning(budget.Id, fraction, spent, budget.LimitUsd,
                budget.IsTheVisitorsOwn, BudgetTotal.OpensAgain(budget.Scope, today)))
            .ToList();
    }
}
