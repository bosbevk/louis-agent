using System.Text.Json;
using LouisAgent.Web.Now;
using LouisAgent.Web.Now.Phases;

namespace LouisAgent.Web.Tests.Now;

/// <summary>
/// The report a site's host sends and its /now page reads: it goes to JSON and comes back the same, with its days
/// written as plain ISO days and the time it was read in UTC.
/// </summary>
public class NowReportTests
{
    private static readonly NowReport Sample = new(
        new DateTimeOffset(2026, 11, 30, 19, 2, 21, TimeSpan.Zero),
        [
            new BusyItem("F169", "The look of the sites", new DateOnly(2026, 11, 22), 5, 8, WorkPhase.Now),
            new BusyItem("FX61", "A slow page", new DateOnly(2026, 11, 21), 0, 0, WorkPhase.Fixes),
            new BusyItem("F900", "A piece of unknown phase", new DateOnly(2026, 11, 20), 0, 0, null)
        ],
        [new ShippedDay(new DateOnly(2026, 11, 22), [new ShippedItem("F169.4", "Flat has no depth")], 5)],
        [new Milestone(2, "Agents that build things", "Around 2027-01-25", "Agents that build small things")])
    {
        CurrentMilestone = new Milestone(1, "The engine and the API", "Around 2026-12-21")
    };

    /// <summary>What the host writes is what the page reads, every part of it.</summary>
    [Test]
    public void AReport_GoesToJsonAndBack_Unchanged()
    {
        var json = JsonSerializer.Serialize(Sample, NowJson.Options);
        var read = JsonSerializer.Deserialize<NowReport>(json, NowJson.Options);

        Assert.That(read, Is.Not.Null);
        Assert.That(read!.ReadAt, Is.EqualTo(Sample.ReadAt));
        Assert.That(read.Busy, Is.EqualTo(Sample.Busy));
        Assert.That(read.Shipped.Single().Day, Is.EqualTo(Sample.Shipped.Single().Day));
        Assert.That(read.Shipped.Single().Items, Is.EqualTo(Sample.Shipped.Single().Items));
        Assert.That(read.Shipped.Single().Fixes, Is.EqualTo(5));
        Assert.That(read.Milestones, Is.EqualTo(Sample.Milestones));
        Assert.That(read.CurrentMilestone, Is.EqualTo(Sample.CurrentMilestone));
    }

    /// <summary>A day is written as the day alone, and the time it was read as UTC.</summary>
    [Test]
    public void DaysAreIsoDays_AndTheReadTimeIsUtc()
    {
        var json = JsonSerializer.Serialize(Sample, NowJson.Options);

        Assert.That(json, Does.Contain("\"lastWorkedOn\":\"2026-11-22\""));
        Assert.That(json, Does.Contain("\"day\":\"2026-11-22\""));
        Assert.That(json, Does.Contain("\"readAt\":\"2026-11-30T19:02:21+00:00\""));
    }

    /// <summary>
    /// A busy piece's phase is written by its wire name, in lower case, never as a number, and a
    /// piece with no phase says so.
    /// </summary>
    [Test]
    public void APhase_IsWrittenByItsWireName()
    {
        var json = JsonSerializer.Serialize(Sample, NowJson.Options);

        Assert.Multiple(() =>
        {
            Assert.That(json, Does.Contain("\"phase\":\"now\""));
            Assert.That(json, Does.Contain("\"phase\":\"fixes\""));
            Assert.That(json, Does.Contain("\"phase\":null"));
        });
    }

    /// <summary>A field the page doesn't know is refused, so the host and the page can't drift apart unseen.</summary>
    [Test]
    public void AnUnknownField_IsRefused()
    {
        const string json = """
                            {"readAt":"2026-11-30T19:02:21+00:00","busy":[],"shipped":[],"milestones":[],"extra":1}
                            """;

        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<NowReport>(json, NowJson.Options));
    }
}
