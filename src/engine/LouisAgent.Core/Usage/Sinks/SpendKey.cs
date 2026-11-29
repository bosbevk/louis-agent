namespace LouisAgent.Core.Usage.Sinks;

/// <summary>
/// The name of one running total in a <see cref="SpendTally"/>: whose spending it adds up, and for which day or month.
/// A month is named by its first day, so any day of it names the same total.
/// </summary>
/// <remarks>
/// A value with a factory per total (ADR 0126's <c>Of</c>), so a key is always made whole and two keys for the same
/// total are equal, which is what a dictionary needs.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0040-records-for-values-classes-for-things.md">ADR 0040: records for values, classes for things</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0046-dates-are-utc.md">ADR 0046: dates are UTC</seealso>
public sealed record SpendKey
{
    private SpendKey(SpendKeyKind kind, string? name, DateOnly? day)
    {
        Kind = kind;
        Name = name;
        Day = day;
    }

    /// <summary>Which total it names.</summary>
    public SpendKeyKind Kind { get; }

    /// <summary>The session, run, task, visitor's tag or service; none for everything.</summary>
    public string? Name { get; }

    /// <summary>The UTC day it covers, or a month's first day; none for a session, a run or a task.</summary>
    public DateOnly? Day { get; }

    /// <summary>Whether it covers one day, and so ends when the day turns.</summary>
    public bool IsOfADay => Kind is SpendKeyKind.VisitorDay or SpendKeyKind.ServiceDay or SpendKeyKind.Day;

    /// <summary>One session's spending.</summary>
    public static SpendKey OfSession(string session) => new(SpendKeyKind.Session, session, null);

    /// <summary>One run's spending.</summary>
    public static SpendKey OfRun(string run) => new(SpendKeyKind.Run, run, null);

    /// <summary>One task's spending.</summary>
    public static SpendKey OfTask(string task) => new(SpendKeyKind.Task, task, null);

    /// <summary>One visitor's spending on a day, by the tag the host made of them for it.</summary>
    public static SpendKey OfVisitor(string tag, DateOnly day) => new(SpendKeyKind.VisitorDay, tag, day);

    /// <summary>One service's sessions' spending on a day.</summary>
    public static SpendKey OfServiceDay(string service, DateOnly day) => new(SpendKeyKind.ServiceDay, service, day);

    /// <summary>One service's sessions' spending in the month the day falls in.</summary>
    public static SpendKey OfServiceMonth(string service, DateOnly day) =>
        new(SpendKeyKind.ServiceMonth, service, FirstOfMonth(day));

    /// <summary>Everything spent on a day.</summary>
    public static SpendKey OfDay(DateOnly day) => new(SpendKeyKind.Day, null, day);

    /// <summary>Everything spent in the month the day falls in.</summary>
    public static SpendKey OfMonth(DateOnly day) => new(SpendKeyKind.Month, null, FirstOfMonth(day));

    /// <summary>The month's first day, which names the whole month.</summary>
    private static DateOnly FirstOfMonth(DateOnly day) => new(day.Year, day.Month, 1);
}
