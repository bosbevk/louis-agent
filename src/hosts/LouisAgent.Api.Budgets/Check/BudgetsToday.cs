using LouisAgent.Api.Contracts.Budgets.Replies;

namespace LouisAgent.Api.Budgets.Check;

/// <summary>
/// Counts what each budget did today, its warnings and the requests it stopped, for the admin's page (F7.2). The
/// counts start again when the day turns, in UTC, and, kept in memory, when the host starts; so they say since when
/// they were kept (FX271).
/// </summary>
/// <param name="startedAt">When the host started counting.</param>
internal sealed class BudgetsToday(DateTimeOffset startedAt)
{
    private readonly Lock _gate = new();
    private readonly Dictionary<string, (int Warnings, int Stops)> _counts = new(StringComparer.Ordinal);
    private DateOnly? _day;

    /// <summary>A budget gave a warning today.</summary>
    public void Warned(string budgetId, DateOnly today) => Add(budgetId, today, warnings: 1, stops: 0);

    /// <summary>A budget stopped a request today.</summary>
    public void Stopped(string budgetId, DateOnly today) => Add(budgetId, today, warnings: 0, stops: 1);

    /// <summary>Each budget that warned or stopped today, by id; none on a quiet day.</summary>
    public IReadOnlyList<BudgetToday> Of(DateOnly today)
    {
        lock (_gate)
        {
            TurnTo(today);
            return
            [
                .. _counts.OrderBy(count => count.Key, StringComparer.Ordinal)
                    .Select(count => new BudgetToday(count.Key, count.Value.Warnings, count.Value.Stops))
            ];
        }
    }

    /// <summary>
    /// Since when today's counts were kept: when the host started, on the day it started; none after that, when they
    /// cover the whole day.
    /// </summary>
    public DateTimeOffset? Since(DateOnly today) =>
        DateOnly.FromDateTime(startedAt.UtcDateTime) == today ? startedAt : null;

    /// <summary>Adds to a budget's counts for today.</summary>
    private void Add(string budgetId, DateOnly today, int warnings, int stops)
    {
        lock (_gate)
        {
            TurnTo(today);
            var (warned, stopped) = _counts.GetValueOrDefault(budgetId);
            _counts[budgetId] = (warned + warnings, stopped + stops);
        }
    }

    /// <summary>When the day has turned since the counts began, they start again.</summary>
    private void TurnTo(DateOnly today)
    {
        if (_day == today) return;

        _counts.Clear();
        _day = today;
    }
}
