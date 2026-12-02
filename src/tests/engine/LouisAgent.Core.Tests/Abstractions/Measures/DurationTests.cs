using LouisAgent.Abstractions.Measures;

namespace LouisAgent.Core.Tests.Abstractions.Measures;

/// <summary>
/// A length of time is written in the largest unit it fills whole, singular or plural, and in a smaller one when no
/// larger holds it whole, so a limit the model reads is never rounder than the one enforced.
/// </summary>
public class DurationTests
{
    /// <summary>A time that fills a unit whole is written in it: "5 minutes", "1 minute", "20 seconds".</summary>
    [TestCase(300, "5 minutes")]
    [TestCase(60, "1 minute")]
    [TestCase(120, "2 minutes")]
    [TestCase(20, "20 seconds")]
    [TestCase(1, "1 second")]
    [TestCase(90, "90 seconds")]
    [TestCase(3600, "1 hour")]
    [TestCase(5400, "90 minutes")]
    [TestCase(86400, "1 day")]
    public void ATime_IsWrittenInTheLargestUnitItFillsWhole(int seconds, string written) =>
        Assert.That(new Duration(TimeSpan.FromSeconds(seconds)).Text, Is.EqualTo(written));

    /// <summary>A time under a second, or one that no second holds whole, is written in milliseconds.</summary>
    [TestCase(300, "300 milliseconds")]
    [TestCase(1500, "1,500 milliseconds")]
    public void ATimeNoSecondHoldsWhole_IsWrittenInMilliseconds(int milliseconds, string written) =>
        Assert.That(new Duration(TimeSpan.FromMilliseconds(milliseconds)).Text, Is.EqualTo(written));
}
