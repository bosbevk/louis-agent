using LouisAgent.SiteNow.Reading;
using LouisAgent.Web.Now;

namespace LouisAgent.SiteNow.Tests.Reading;

/// <summary>
/// The work log turns into what landed day by day: the features and cleanups by their headlines, the fixes counted,
/// the last three weeks only. It reads a copy of the real work log, so the numbers are the repository's own.
/// </summary>
public class WorkLogReaderTests
{
    /// <summary>The day the copy was taken, so the window falls where it fell that day.</summary>
    private static readonly DateOnly Today = new(2026, 11, 30);

    /// <summary>A busy day in the copy: eight features and six cleanups landed, and seven fixes.</summary>
    private static readonly DateOnly TwentySecondOfNovember = new(2026, 11, 22);

    /// <summary>The copy of the work log as it was on that day.</summary>
    private static string WorkLog =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Reading", "Fixtures", "work-log.md"));

    /// <summary>A day's features and cleanups are its items, and its fixes are only counted.</summary>
    [Test]
    public void TheTwentySecondOfNovember_HasItsItems_AndCountsItsFixes()
    {
        var shipped = WorkLogReader.Read(WorkLog, Today);

        var day = shipped.FirstOrDefault(day => day.Day == TwentySecondOfNovember);
        Assert.That(day, Is.Not.Null, "the day is read");
        Assert.Multiple(() =>
        {
            Assert.That(day!.Items, Has.Count.EqualTo(14));
            Assert.That(day.Fixes, Is.EqualTo(7));
            Assert.That(day.Items.Select(item => item.Id), Does.Not.Contain("FX220"));
        });
    }

    /// <summary>
    /// A headline is a row's words before its colon, without the note that says whose child it is or that it closed,
    /// and a comma that is part of the headline stays.
    /// </summary>
    [TestCase("F169.4", "Flat has no depth")]
    [TestCase("F140", "A host names its parts with one builder")]
    [TestCase("F185.5", "The card, the brand and the close")]
    [TestCase("CL69", "The old words left in code")]
    public void AnItem_ReadsAsItsHeadline(string id, string headline)
    {
        var shipped = WorkLogReader.Read(WorkLog, Today);

        var headlines = shipped.SelectMany(day => day.Items).ToDictionary(item => item.Id, item => item.Headline);
        Assert.That(headlines, Does.ContainKey(id).WithValue(headline));
    }

    /// <summary>No headline runs past what a tile's title can hold, a row with no colon in it neither.</summary>
    [Test]
    public void NoHeadline_RunsPastSixtyCharacters()
    {
        var shipped = WorkLogReader.Read(WorkLog, Today);

        var headlines = shipped.SelectMany(day => day.Items).Select(item => item.Headline).ToList();
        Assert.That(headlines, Is.Not.Empty);
        Assert.That(headlines, Has.All.Length.InRange(1, 60));
    }

    /// <summary>Only the last 21 days are read, today among them, and the newest day comes first.</summary>
    [Test]
    public void OnlyTheLastThreeWeeks_AreRead_NewestFirst()
    {
        var shipped = WorkLogReader.Read(WorkLog, Today);

        var days = shipped.Select(day => day.Day).ToList();
        Assert.That(days, Is.Not.Empty);
        Assert.Multiple(() =>
        {
            Assert.That(days, Is.Ordered.Descending);
            Assert.That(days[0], Is.EqualTo(Today));
            Assert.That(days[^1], Is.EqualTo(new DateOnly(2026, 11, 10)));
        });
    }
}
