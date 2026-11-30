using LouisAgent.SiteNow.Reading;

namespace LouisAgent.SiteNow.Tests.Reading;

/// <summary>
/// A headline too long for a tile ends where a person would end it: at the last whole clause that fits, and only
/// when no clause fits, at the last whole word.
/// </summary>
public class HeadlineReaderTests
{
    /// <summary>A long row ends at its last whole clause, never on a dangling word.</summary>
    [Test]
    public void ALongHeadline_EndsAtItsLastWholeClause()
    {
        const string what = "Two themes a visitor picks between, glass and flat, each light and dark, remembered";

        Assert.That(HeadlineReader.Read(what), Is.EqualTo("Two themes a visitor picks between, glass and flat"));
    }

    /// <summary>A long first clause, with no comma before the limit, ends at its last whole word.</summary>
    [Test]
    public void ALongFirstClause_EndsAtItsLastWholeWord()
    {
        const string what = "One very long first clause that runs on and on past what any tile can hold, and more";

        string headline = HeadlineReader.Read(what);

        Assert.Multiple(() =>
        {
            Assert.That(headline, Is.EqualTo("One very long first clause that runs on and on past what any"));
            Assert.That(headline, Has.Length.LessThanOrEqualTo(HeadlineReader.Limit));
        });
    }

    /// <summary>A headline that fits stays whole, its commas too.</summary>
    [Test]
    public void AShortHeadline_StaysWhole()
    {
        Assert.That(HeadlineReader.Read("The card, the brand and the close"),
            Is.EqualTo("The card, the brand and the close"));
    }
}
