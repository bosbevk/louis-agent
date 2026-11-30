using LouisAgent.Web.Controls.Now;
using LouisAgent.Web.Controls.Now.Parts;
using LouisAgent.Web.Now;

namespace LouisAgent.Web.Tests.Controls.Now;

/// <summary>
/// Every part of the now board has its words, none with a colon or a semicolon, and a day's chips leave out a count
/// of none (ADR 0132).
/// </summary>
public class NowWordsTests
{
    /// <summary>No part of the board is left without its words.</summary>
    [Test]
    public void EveryPart_HasItsWords() =>
        Assert.That(Enum.GetValues<NowPart>().Where(part => string.IsNullOrWhiteSpace(NowWords.Words[part])),
            Is.Empty);

    /// <summary>No words of the board hold a colon or a semicolon: two clauses are two sentences.</summary>
    [Test]
    public void NoWords_HoldAColonOrASemicolon() =>
        Assert.That(NowWords.Words.InOrder.Where(text => text.Contains(':') || text.Contains(';')), Is.Empty);

    /// <summary>A day of only fixes, or with no fixes at all, shows only the chip it has a count for.</summary>
    [Test]
    public void ADaysChips_LeaveOutACountOfNone()
    {
        var onlyFixes = new ShippedDay(new DateOnly(2026, 11, 19), [], 2);
        var noFixes = new ShippedDay(new DateOnly(2026, 11, 18), [new ShippedItem("F160", "A thing")], 0);

        Assert.Multiple(() =>
        {
            Assert.That(NowWords.SayChips(NowWords.Words, onlyFixes), Is.EqualTo(new[] { "2 fixes" }));
            Assert.That(NowWords.SayChips(NowWords.Words, noFixes), Is.EqualTo(new[] { "1 shipped" }));
        });
    }
}
