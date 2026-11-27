namespace LouisAgent.Core.Usage.Periods;

/// <summary>
/// A stretch of whole UTC days a ledger is read for, such as one day or one month, which says whether a request
/// falls in it. So "today" and "this month" mean the same thing wherever the ledger is added up.
/// </summary>
/// <remarks>
/// Fowler's Range: the period is one value that answers whether it holds a time, instead of each reader comparing
/// dates its own way. Louis's pick, over each reader keeping its own two helpers (the same rule in two places) and over
/// one reader opening its helpers to another.
/// </remarks>
/// <param name="First">The period's first day.</param>
/// <param name="Last">The period's last day, held whole.</param>
/// <seealso href="https://martinfowler.com/eaaDev/Range.html">Fowler: Range</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0046-dates-are-utc.md">ADR 0046: dates are UTC</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0123-ask-the-type.md">ADR 0123: ask the type</seealso>
public sealed record UsagePeriod(DateOnly First, DateOnly Last)
{
    /// <summary>The one day given.</summary>
    public static UsagePeriod DayOf(DateOnly day) => new(day, day);

    /// <summary>The whole month the day falls in.</summary>
    public static UsagePeriod MonthOf(DateOnly day)
    {
        var first = new DateOnly(day.Year, day.Month, 1);
        return new UsagePeriod(first, first.AddMonths(1).AddDays(-1));
    }

    /// <summary>Whether a time falls in the period, by its UTC day.</summary>
    public bool Holds(DateTimeOffset at)
    {
        var day = DateOnly.FromDateTime(at.UtcDateTime);
        return day >= First && day <= Last;
    }
}
