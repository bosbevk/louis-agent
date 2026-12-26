namespace LouisAgent.Core.Usage.Sinks.Totals;

/// <summary>One sum for each <see cref="SpendKey"/>, added to as requests come. Whoever holds it guards it.</summary>
internal sealed class RunningTotals
{
    private readonly Dictionary<SpendKey, decimal> _sums = [];

    /// <summary>What a total holds so far; nothing added is 0.</summary>
    public decimal Of(SpendKey key) => _sums.GetValueOrDefault(key);

    /// <summary>Adds the amount to each of these totals.</summary>
    public void Add(decimal amount, IEnumerable<SpendKey> keys)
    {
        foreach (var key in keys) _sums[key] = Of(key) + amount;
    }

    /// <summary>Drops the totals that cover one day, once that day is over.</summary>
    public void ForgetDays()
    {
        foreach (var pastDay in _sums.Keys.Where(key => key.IsOfADay).ToList()) _sums.Remove(pastDay);
    }

    /// <summary>Starts every total again.</summary>
    public void Clear() => _sums.Clear();
}
