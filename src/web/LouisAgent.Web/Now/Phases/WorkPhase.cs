using LouisAgent.Choices;

namespace LouisAgent.Web.Now.Phases;

/// <summary>
/// Where a piece of open work stands in the plan: being built now, next, later, a cleanup, a fix, or waiting on
/// something. A busy tile with no parts to count says its phase instead.
/// </summary>
/// <remarks>
/// A choice from a fixed set, so an enum, read once where it enters and written by its wire name, the same text the
/// report's JSON carries, never a number.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0024-choices-are-enums.md">ADR 0024: choices are enums</seealso>
public enum WorkPhase
{
    /// <summary>Being built now.</summary>
    [WireName("now")] Now,

    /// <summary>Next in line, after what is being built now.</summary>
    [WireName("next")] Next,

    /// <summary>Planned for later.</summary>
    [WireName("later")] Later,

    /// <summary>A cleanup of what is already there.</summary>
    [WireName("cleanups")] Cleanups,

    /// <summary>A fix of something that broke.</summary>
    [WireName("fixes")] Fixes,

    /// <summary>Waiting on something before it can go on.</summary>
    [WireName("waiting")] Waiting
}
