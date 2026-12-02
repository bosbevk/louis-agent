using System.Globalization;
using LouisAgent.Abstractions.Settings;

namespace LouisAgent.Core.Tests.Abstractions.Settings;

/// <summary>Each end of a setting's range is the value its name says, as a range check reads it.</summary>
public class SettingBoundsTests
{
    /// <summary>The waits read as one second, one day and the longest time there is.</summary>
    [Test]
    public void TheWaits_AreWhatTheirNamesSay() =>
        Assert.That(
            new[] { SettingBounds.OneSecond, SettingBounds.OneDay, SettingBounds.LongestTime }
                .Select(text => TimeSpan.Parse(text, CultureInfo.InvariantCulture)),
            Is.EqualTo(new[] { TimeSpan.FromSeconds(1), TimeSpan.FromDays(1), TimeSpan.MaxValue }));

    /// <summary>The sizes read as one byte and the most bytes there are.</summary>
    [Test]
    public void TheSizes_AreWhatTheirNamesSay() =>
        Assert.That(
            new[] { SettingBounds.OneByte, SettingBounds.MostBytes }
                .Select(text => long.Parse(text, CultureInfo.InvariantCulture)),
            Is.EqualTo(new[] { 1L, long.MaxValue }));
}
