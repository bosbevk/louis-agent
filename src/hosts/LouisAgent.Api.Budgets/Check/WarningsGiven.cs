using LouisAgent.Core.Usage.Sinks;

namespace LouisAgent.Api.Budgets.Check;

/// <summary>
/// Remembers which warnings have been given, each budget's threshold once per total, so a chat isn't told "80%" at
/// every request after it. A day's total names its day, so tomorrow's warning is a new one; the month's turn forgets
/// them all, as the running total does.
/// </summary>
internal sealed class WarningsGiven
{
    private readonly Lock _gate = new();
    private readonly HashSet<(string BudgetId, SpendKey Total, decimal Fraction)> _given = [];
    private DateOnly? _month;

    /// <summary>Whether this is the first time this warning is given, and from now on it has been.</summary>
    public bool FirstTime(string budgetId, SpendKey total, decimal fraction, DateOnly today)
    {
        var month = new DateOnly(today.Year, today.Month, 1);
        lock (_gate)
        {
            if (_month != month)
            {
                _given.Clear();
                _month = month;
            }

            return _given.Add((budgetId, total, fraction));
        }
    }
}
