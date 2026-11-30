namespace LouisAgent.Web.Tests.Components.Chat;

/// <summary>
/// Where the message list stops when it scrolls to its end, with its script run as it ships. It goes to the end,
/// but an answer that ends in choice cards and is taller than the box stops at its first line, so a reader sees the
/// answer's words above the cards and not the cards alone.
/// </summary>
public class MessageListScrollTests
{
    /// <summary>Turns a thousand pixels tall together.</summary>
    private const int Height = 1000;

    /// <summary>A short box, as a guide standing in a place on a page has.</summary>
    private const int Box = 300;

    /// <summary>An answer taller than the box: it starts further from the end than the box is tall.</summary>
    private const int TallAnswerStart = 600;

    /// <summary>An answer the box holds whole.</summary>
    private const int ShortAnswerStart = 800;

    /// <summary>A tall answer that ends in cards stays at its first line, the cards below it.</summary>
    [Test]
    public void ATallAnswerThatEndsInCards_StopsAtItsFirstLine()
    {
        var list = new ScrolledList(Height, Box) { AnswerStart = TallAnswerStart, EndsInCards = true };

        Assert.That(list.ScrollToEnd(), Is.EqualTo(TallAnswerStart));
    }

    /// <summary>An answer with cards that the box holds whole is shown whole, at the list's end.</summary>
    [Test]
    public void AnAnswerWithCardsThatFits_GoesToTheEnd()
    {
        var list = new ScrolledList(Height, Box) { AnswerStart = ShortAnswerStart, EndsInCards = true };

        Assert.That(list.ScrollToEnd(), Is.EqualTo(list.End));
    }

    /// <summary>A tall answer of words alone is followed to its end, where its reader is.</summary>
    [Test]
    public void ATallAnswerOfWordsAlone_GoesToTheEnd()
    {
        var list = new ScrolledList(Height, Box) { AnswerStart = TallAnswerStart };

        Assert.That(list.ScrollToEnd(), Is.EqualTo(list.End));
    }

    /// <summary>A list that shows no turn goes to its end.</summary>
    [Test]
    public void AListWithNoTurn_GoesToTheEnd()
    {
        var list = new ScrolledList(Height, Box);

        Assert.That(list.ScrollToEnd(), Is.EqualTo(list.End));
    }
}
