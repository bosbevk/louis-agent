namespace LouisAgent.Core.Usage.Sinks;

/// <summary>
/// Which running total a <see cref="SpendKey"/> names: one session's, run's or task's, one visitor's day, one
/// service's day or month, or everything in a day or a month.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0024-choices-are-enums.md">ADR 0024: choices are enums</seealso>
public enum SpendKeyKind
{
    /// <summary>What one session has spent this month.</summary>
    Session,

    /// <summary>What one run, such as an eval run, has spent this month.</summary>
    Run,

    /// <summary>What one task a caller named has spent this month.</summary>
    Task,

    /// <summary>What one visitor spent today, by their day's tag.</summary>
    VisitorDay,

    /// <summary>What one service's sessions spent today, such as the open door's.</summary>
    ServiceDay,

    /// <summary>What one service's sessions spent this month.</summary>
    ServiceMonth,

    /// <summary>Everything spent today.</summary>
    Day,

    /// <summary>Everything spent this month.</summary>
    Month
}
