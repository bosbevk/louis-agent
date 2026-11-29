using LouisAgent.Api.Contracts.Budgets;
using LouisAgent.Api.Contracts.Budgets.Replies;
using LouisAgent.Api.Endpoints.Routing;
using LouisAgent.Core.Usage.Periods;
using LouisAgent.Core.Usage.Records;
using LouisAgent.Core.Usage.Reports;

namespace LouisAgent.Api.Budgets;

/// <summary>
/// What has been spent, for the budgets page: today and this month, by everyone and by the visitors, and the most any
/// one visitor spent today, from the ledger's records. A request nobody could price is counted apart, never as free.
/// </summary>
/// <remarks>
/// Pure, as the admin overview's reader is, so a test hands it records and reads the reply: the route reads the
/// month's ledger file, and this does the adding up, with the ledger's own total and period.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0007-measure-every-request.md">ADR 0007: measure every request</seealso>
internal static class BudgetUse
{
    /// <summary>The key a total here is made under; nothing is grouped by it.</summary>
    private const string TotalKey = "budgets";

    /// <summary>What was spent on the day given and in its month.</summary>
    public static BudgetUseReply Of(DateOnly today, IReadOnlyList<UsageRecord> ledger)
    {
        // A subagent's own request is counted once, in its parent's roll-up, as the budgets' running total counts it.
        var month = ledger.Where(record => !record.IsRolledUpByItsParent && UsagePeriod.MonthOf(today).Holds(record.At))
            .ToList();
        var day = month.Where(record => UsagePeriod.DayOf(today).Holds(record.At)).ToList();

        // Each visitor's day, by their tag, and the most any one of them spent: nothing on a day no visitor came.
        var mostByOne = day.Where(record => record.Visitor is not null).GroupBy(record => record.Visitor)
            .Select(visitor => CostOf(visitor)).DefaultIfEmpty(0m).Max();
        return new BudgetUseReply(PeriodOf(day), PeriodOf(month), mostByOne,
            UsageReport.Total(TotalKey, month).Unpriced);
    }

    /// <summary>One visitor's day, by their tag, against the tightest day's budget for each visitor.</summary>
    public static VisitorBudgetReply OfVisitor(DateOnly today, IReadOnlyList<UsageRecord> ledger, string tag,
        IReadOnlyList<Budget> budgets)
    {
        var limits = budgets.Where(budget => budget.LimitsEachVisitorsDay).Select(budget => budget.LimitUsd).ToList();
        var theirs = ledger.Where(record =>
                record.Visitor == tag && !record.IsRolledUpByItsParent && UsagePeriod.DayOf(today).Holds(record.At))
            .ToList();
        return new VisitorBudgetReply(limits.Count == 0 ? null : limits.Min(), CostOf(theirs));
    }

    /// <summary>A period's spending, by everyone and by the sessions the open door let in.</summary>
    private static BudgetPeriodUse PeriodOf(List<UsageRecord> records) =>
        new(CostOf(records), CostOf(records.Where(record => record.Service == OpenDoor.LedgerService)));

    /// <summary>
    /// What the requests cost in US dollars: nothing when there were none, and unknown when there were some but none
    /// was priced (FX261: an empty day read as unknown).
    /// </summary>
    private static decimal? CostOf(IEnumerable<UsageRecord> requests)
    {
        var asked = requests.ToList();
        return asked.Count == 0 ? 0m : UsageReport.Total(TotalKey, asked).Cost;
    }
}
