using LouisAgent.Site.Content.Now;
using LouisAgent.Site.Content.Now.Parts;
using LouisAgent.Web.Controls.Now;

namespace LouisAgent.Site.Tests.Content.Now;

/// <summary>
/// The /now page's words: every part has its words, none breaks a sentence with a colon or a semicolon, none names a
/// person, and the moment the report was read is said in the visitor's own time.
/// </summary>
public class NowPageWordsTests
{
    /// <summary>The page's words and what it says around the live board, in one list.</summary>
    private static IEnumerable<string> AllWords() => NowPageWords.Words.InOrder.Concat(NowPageWords.Reading.InOrder);

    /// <summary>Every part has words, and none of them is empty.</summary>
    [Test]
    public void EveryPart_HasItsWords() =>
        Assert.That(AllWords().Where(string.IsNullOrWhiteSpace), Is.Empty);

    /// <summary>No part's words hold a colon or a semicolon: two clauses are two sentences.</summary>
    [Test]
    public void NoPart_HoldsAColonOrASemicolon() =>
        Assert.That(AllWords().Where(text => text.Contains(':') || text.Contains(';')), Is.Empty);

    /// <summary>The business speaks, so no part's words name the person who runs the site.</summary>
    [Test]
    public void NoPart_NamesAPerson() =>
        Assert.That(AllWords().Where(text => text.Contains("Louis")), Is.Empty);

    /// <summary>The moment it was read is said in the visitor's zone, two hours ahead of UTC here.</summary>
    [Test]
    public void TheReadLine_SaysTheMoment_InTheVisitorsZone()
    {
        var twoHoursAhead = TimeZoneInfo.CreateCustomTimeZone("Two ahead", TimeSpan.FromHours(2), "Two ahead",
            "Two ahead");

        string line = LiveNowWords.SayReadAt(NowPageWords.Reading,
            new DateTimeOffset(2026, 11, 22, 12, 10, 0, TimeSpan.Zero), twoHoursAhead);

        Assert.That(line, Is.EqualTo("Updated on 22 Nov 2026 at 14:10."));
    }

    /// <summary>The page's title is its menu name, then the site's, as the site's other pages end.</summary>
    [Test]
    public void ThePagesTitle_IsItsMenuName_ThenTheSites() =>
        Assert.That(NowPageWords.PageTitle, Is.EqualTo($"{NowPageWords.Words[NowPagePart.Name]} · louis-agent"));
}
