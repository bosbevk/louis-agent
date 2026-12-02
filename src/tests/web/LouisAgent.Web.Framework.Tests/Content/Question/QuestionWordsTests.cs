using LouisAgent.Web.Framework.Content.Question;

namespace LouisAgent.Web.Framework.Tests.Content.Question;

/// <summary>
/// The Overview's words on the question behind the framework: every part has its words, and none breaks a sentence
/// with a colon or a semicolon.
/// </summary>
public class QuestionWordsTests
{
    /// <summary>Every part has words, and none of them is empty.</summary>
    [Test]
    public void EveryPart_HasItsWords() =>
        Assert.That(QuestionWords.Words.InOrder.Where(string.IsNullOrWhiteSpace), Is.Empty);

    /// <summary>No part's words hold a colon or a semicolon: two clauses are two sentences.</summary>
    [Test]
    public void NoPart_HoldsAColonOrASemicolon() =>
        Assert.That(QuestionWords.Words.InOrder.Where(text => text.Contains(':') || text.Contains(';')), Is.Empty);
}
