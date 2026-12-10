using LouisAgent.Web.Evals.Public.Words;
using LouisAgent.Web.Evals.Public.Words.Parts;

namespace LouisAgent.Web.Evals.Public.Tests.Words;

/// <summary>
/// Every part of the public Evals page has its words, a visitor reads none with a colon or a semicolon, and the
/// page's description is the length a search engine shows (ADR 0132).
/// </summary>
public class PublicEvalsWordsTests
{
    /// <summary>The shortest and longest description a search engine shows whole, as the page's head says.</summary>
    private const int ShortestDescription = 50, LongestDescription = 170;

    /// <summary>No part of the page is left without its words.</summary>
    [Test]
    public void EveryPart_HasItsWords() =>
        Assert.That(Enum.GetValues<PublicEvalsPart>()
            .Where(part => string.IsNullOrWhiteSpace(PublicEvalsWords.Words[part])), Is.Empty);

    /// <summary>Two clauses are two sentences, so no words a visitor reads hold a colon or a semicolon.</summary>
    [Test]
    public void NoWords_HoldAColonOrASemicolon() =>
        Assert.That(Enum.GetValues<PublicEvalsPart>()
            .Where(part => PublicEvalsWords.Words[part].IndexOfAny([':', ';']) >= 0), Is.Empty);

    /// <summary>The page's description is as long as a search engine shows under the title.</summary>
    [Test]
    public void TheDescription_IsTheLengthASearchEngineShows() =>
        Assert.That(PublicEvalsWords.Words[PublicEvalsPart.PageDescription].Length,
            Is.InRange(ShortestDescription, LongestDescription));

    /// <summary>A day is said as a person writes it, in the browser's own time.</summary>
    [Test]
    public void ADay_IsSaidAsAPersonWritesIt() =>
        Assert.That(PublicEvalsWords.FormatDay(new DateTimeOffset(2026, 12, 9, 12, 0, 0, TimeSpan.Zero)),
            Is.EqualTo("9 December 2026"));
}
