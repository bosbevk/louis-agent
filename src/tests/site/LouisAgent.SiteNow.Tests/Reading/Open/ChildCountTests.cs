using LouisAgent.SiteNow.Reading.Open;

namespace LouisAgent.SiteNow.Tests.Reading.Open;

/// <summary>
/// An open row says how many children its work has in its own words, "seven children" or "8 children", and that
/// number is read. Words that name no number, such as "its first child" or "proposed children", say no count.
/// </summary>
public class ChildCountTests
{
    /// <summary>A number word or digits right before "children" is the count.</summary>
    [TestCase("a parent with three children: F130.1 the host by name", 3)]
    [TestCase("nothing lost; seven children, F131.1, F131.2", 7)]
    [TestCase("worn by every page, in Eight Children", 8)]
    [TestCase("split into 12 children", 12)]
    [TestCase("built in seven children. F169.1 flat's line", 7)]
    public void ACountBeforeChildren_IsRead(string words, int count)
    {
        bool read = ChildCount.TryRead(words, out int children);

        Assert.Multiple(() =>
        {
            Assert.That(read, Is.True);
            Assert.That(children, Is.EqualTo(count));
        });
    }

    /// <summary>
    /// Words that name children without a number, or a number that isn't right before them, say no count.
    /// </summary>
    [TestCase("its first child, F43.1, is durable sessions")]
    [TestCase("three templates and the proposed children")]
    [TestCase("children come later")]
    [TestCase("F41.1 each tool's effect, F41.2 approval per effect, F41.3 typed drafts")]
    public void WordsWithNoCount_SayNone(string words) =>
        Assert.That(ChildCount.TryRead(words, out _), Is.False);
}
