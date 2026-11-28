using LouisAgent.Core.Usage.Periods;

namespace LouisAgent.Core.Tests.Usage.Periods;

/// <summary>
/// A day holds its own UTC hours and no others; a month holds its first and last days and not the next.
/// </summary>
public class UsagePeriodTests
{
    private static readonly DateOnly Day = new(2026, 11, 27);

    /// <summary>A day holds its UTC hours from first to last.</summary>
    [TestCase("2026-11-27T00:00:00Z", true)]
    [TestCase("2026-11-27T23:59:59Z", true)]
    [TestCase("2026-11-26T23:59:59Z", false)]
    [TestCase("2026-11-28T00:00:00Z", false)]
    public void ADay_HoldsItsOwnUtcHours(string at, bool held) =>
        Assert.That(UsagePeriod.DayOf(Day).Holds(DateTimeOffset.Parse(at)), Is.EqualTo(held));

    /// <summary>A time is placed by its UTC day, not by the zone it was written in.</summary>
    [Test]
    public void ATime_IsPlacedByItsUtcDay() =>
        Assert.That(UsagePeriod.DayOf(Day).Holds(DateTimeOffset.Parse("2026-11-28T01:00:00+02:00")), Is.True,
            "23:00 UTC on the 27th, though the 28th where it was written");

    /// <summary>A month runs from its first day to its last, whatever day it was asked for by.</summary>
    [TestCase("2026-11-01T00:00:00Z", true)]
    [TestCase("2026-11-30T23:59:59Z", true)]
    [TestCase("2026-10-31T23:59:59Z", false)]
    [TestCase("2026-12-01T00:00:00Z", false)]
    public void AMonth_HoldsItsFirstToItsLastDay(string at, bool held) =>
        Assert.That(UsagePeriod.MonthOf(Day).Holds(DateTimeOffset.Parse(at)), Is.EqualTo(held));
}
