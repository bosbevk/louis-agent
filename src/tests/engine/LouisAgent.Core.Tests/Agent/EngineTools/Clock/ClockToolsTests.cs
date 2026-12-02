using LouisAgent.Core.Agent.EngineTools.Clock;
using LouisAgent.Core.Sessions;
using LouisAgent.Core.Tests.Config.Settings;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

namespace LouisAgent.Core.Tests.Agent.EngineTools.Clock;

/// <summary>
/// Today's date and the time where the user is, so "this week" or "recent" isn't a guess; the default zone is the
/// host's own setting, not any one country's.
/// </summary>
public class ClockToolsTests
{
    private const string Johannesburg = "Africa/Johannesburg";

    [Test]
    public void GetToday_IsInTheHostsZone_WithTheWeekdayAndWeek()
    {
        // 20:15 UTC on Tuesday 13 October 2026 is 22:15 in South Africa (UTC+2, no daylight saving).
        var time = new FakeTimeProvider(new DateTimeOffset(2026, 10, 13, 20, 15, 0, TimeSpan.Zero));

        string today = new ClockTools(time, Johannesburg).GetToday();

        Assert.That(today,
            Is.EqualTo(
                "Tuesday 13 October 2026, 22:15 in Africa/Johannesburg (UTC+02:00). ISO: 2026-10-13T22:15:00+02:00. " +
                "Week 42. Part of the day: night."));
    }

    /// <summary>
    /// The part of the day is said, not left to the model to judge from the hour, which once gave "good morning" in
    /// one chat and "good evening" in the next at the same hour.
    /// </summary>
    [TestCase(23, 40, "night")]
    [TestCase(3, 0, "morning")]
    [TestCase(10, 0, "afternoon")]
    [TestCase(16, 0, "evening")]
    [TestCase(19, 59, "evening")]
    [TestCase(20, 0, "night")]
    public void GetToday_SaysThePartOfTheDay(int utcHour, int utcMinute, string part)
    {
        // Johannesburg is UTC+2: 23:40 UTC is 01:40 there.
        var time = new FakeTimeProvider(new DateTimeOffset(2026, 11, 10, utcHour, utcMinute, 0, TimeSpan.Zero));

        Assert.That(new ClockTools(time, Johannesburg).GetToday(), Does.EndWith($"Part of the day: {part}."));
    }

    [Test]
    public void TheHostsZone_IsASetting_AndTheMachinesOwnWhenUnset()
    {
        // Core names no country: an invoice clerk in Berlin gets Berlin's time (CEST, UTC+2 in October).
        var time = new FakeTimeProvider(new DateTimeOffset(2026, 10, 13, 20, 15, 0, TimeSpan.Zero));

        Assert.That(new ClockTools(time, "Europe/Berlin").GetToday(),
            Does.StartWith("Tuesday 13 October 2026, 22:15 in Europe/Berlin"));
        Assert.That(new ClockTools(time).GetToday(), Does.Contain($" in {TimeZoneInfo.Local.Id} "),
            "unset: the machine's own zone");
        Assert.That(BoundSettings.Agent(("HostTimeZone", " Africa/Johannesburg ")).HostTimeZone,
            Is.EqualTo(Johannesburg));
        Assert.That(BoundSettings.Agent().HostTimeZone, Is.Null);
    }

    /// <summary>
    /// A misspelt zone would fall back to the machine's in silence and reach the model's place line hours off, so it
    /// stops the host at start, naming the setting and the value.
    /// </summary>
    [Test]
    public void AZoneThisMachineDoesntKnow_StopsTheHost_AtStartUp()
    {
        var error = Assert.Throws<OptionsValidationException>(() =>
            BoundSettings.Agent(("HostTimeZone", "Africa/Johannesberg")))!;

        Assert.That(error.Message, Does.Contain("Agent:HostTimeZone").And.Contain("Africa/Johannesberg"));
    }

    [Test]
    public void GetToday_CrossesMidnight_ByTheLocalClock()
    {
        // 23:30 UTC is already the next day in South Africa.
        var time = new FakeTimeProvider(new DateTimeOffset(2026, 12, 31, 23, 30, 0, TimeSpan.Zero));

        Assert.That(new ClockTools(time, Johannesburg).GetToday(), Does.StartWith("Friday 1 January 2027, 01:30"));
    }

    [Test]
    public void GetToday_IsInTheUsersTimeZone_WhenTheyShareIt()
    {
        // London is on summer time (UTC+1) in October.
        var time = new FakeTimeProvider(new DateTimeOffset(2026, 10, 13, 20, 15, 0, TimeSpan.Zero));

        string today;
        using (UserPlace.Use(new UserPlace("London, England", "Europe/London")))
            today = new ClockTools(time, Johannesburg).GetToday();

        Assert.That(today, Does.StartWith("Tuesday 13 October 2026, 21:15 in Europe/London (UTC+01:00)"));
    }

    [Test]
    public void AnUnknownTimeZone_FallsBackToTheHosts()
    {
        var time = new FakeTimeProvider(new DateTimeOffset(2026, 10, 13, 20, 15, 0, TimeSpan.Zero));

        using (UserPlace.Use(new UserPlace("Nêrens", "Mars/Olympus")))
            Assert.That(new ClockTools(time, Johannesburg).GetToday(), Does.Contain("22:15 in Africa/Johannesburg"));
        Assert.That(UserPlace.FindTimeZone("Mars/Olympus"), Is.Null);
        Assert.That(new ClockTools(time, "Mars/Olympus").GetToday(), Does.Contain($" in {TimeZoneInfo.Local.Id} "),
            "a bad setting: the machine's own, not a crash");
    }
}
