using LouisAgent.Api.Contracts.Budgets;
using LouisAgent.Api.Endpoints.Routing;
using LouisAgent.Core.Usage.Records;
using LouisAgent.Core.Usage.Sinks;

namespace LouisAgent.Api.Budgets.Check;

/// <summary>
/// Which running total a budget reads for a turn, and when that total starts again. A budget for the visitors covers
/// only the sessions the open door let in, and one for each visitor only a visitor's own; a chat's, a task's or a
/// run's budget reads that chat, task or run alone.
/// </summary>
/// <remarks>
/// A switch on the budget's shape, one arm per kind of total, read top to bottom like a table (ADR 0051).
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0051-flat-conditionals-and-named-endpoints.md">ADR 0051: flat conditionals and named endpoints</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0046-dates-are-utc.md">ADR 0046: dates are UTC</seealso>
internal static class BudgetTotal
{
    /// <summary>The total this budget reads for the turn; none when the budget doesn't cover it.</summary>
    public static SpendKey? For(Budget budget, UsageScope scope, DateOnly today) =>
        For(budget, scope.Session, scope.Tags, today);

    /// <summary>
    /// The total this budget reads for a chat, by its id and the tags it was opened with, as a turn of it would; none
    /// when the budget doesn't cover it.
    /// </summary>
    public static SpendKey? For(Budget budget, string? session, UsageTags tags, DateOnly today)
    {
        if (!Covers(budget.For, tags)) return null;

        return (budget.Scope, budget.For) switch
        {
            (BudgetScope.Session, _) => Named(session, SpendKey.OfSession),
            (BudgetScope.Task, _) => Named(tags.Task, SpendKey.OfTask),
            (BudgetScope.Run, _) => Named(tags.Run, SpendKey.OfRun),
            (BudgetScope.Day, BudgetFor.Everyone) => SpendKey.OfDay(today),
            (BudgetScope.Day, BudgetFor.Visitors) => SpendKey.OfServiceDay(OpenDoor.LedgerService, today),
            (BudgetScope.Day, BudgetFor.EachVisitor) => Named(tags.Visitor, tag => SpendKey.OfVisitor(tag, today)),
            (BudgetScope.Month, BudgetFor.Everyone) => SpendKey.OfMonth(today),
            (BudgetScope.Month, BudgetFor.Visitors) => SpendKey.OfServiceMonth(OpenDoor.LedgerService, today),
            // Each visitor's month can't be kept (Budget.FindProblems), so it reads nothing.
            _ => null
        };
    }

    /// <summary>When a day's or a month's budget starts again, in UTC; a chat's, a task's or a run's doesn't.</summary>
    public static DateTimeOffset? OpensAgain(BudgetScope scope, DateOnly today) => scope switch
    {
        BudgetScope.Day => Midnight(today.AddDays(1)),
        BudgetScope.Month => Midnight(new DateOnly(today.Year, today.Month, 1).AddMonths(1)),
        _ => null
    };

    /// <summary>Whether the turn is a visitor's, in a session the open door let in, not the owner's own.</summary>
    public static bool IsAVisitors(UsageScope scope) => IsAVisitors(scope.Tags);

    /// <summary>Whether a chat opened with these tags is a visitor's, one the open door let in.</summary>
    private static bool IsAVisitors(UsageTags tags) => tags.Service == OpenDoor.LedgerService;

    /// <summary>Whether the budget's "for" takes in a chat opened with these tags.</summary>
    private static bool Covers(BudgetFor who, UsageTags tags) => who switch
    {
        BudgetFor.Everyone => true,
        BudgetFor.Visitors => IsAVisitors(tags),
        BudgetFor.EachVisitor => tags.Visitor is not null,
        _ => throw new ArgumentOutOfRangeException(nameof(who), who, null)
    };

    /// <summary>The total of the name the turn carries; none when it carries none.</summary>
    private static SpendKey? Named(string? name, Func<string, SpendKey> keyOf) => name is null ? null : keyOf(name);

    /// <summary>The start of a UTC day.</summary>
    private static DateTimeOffset Midnight(DateOnly day) => new(day.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
}
