using LouisAgent.Core.Mcp.Messages;

namespace LouisAgent.Core.Mcp.Tests.Messages;

/// <summary>
/// Every character Unicode says a reader may show as nothing is written as its number in the log, and so is the blank
/// of braille, which shows as a space and is none. What shows is left as it is.
/// </summary>
public class UnseenCharacterTests
{
    /// <summary>
    /// Unicode's <c>Default_Ignorable_Code_Point</c>, whole, as version 18.0.0 of its character database lists it, and
    /// the blank of braille.
    /// </summary>
    [TestCase(0x00AD, 0x00AD)]
    [TestCase(0x034F, 0x034F)]
    [TestCase(0x061C, 0x061C)]
    [TestCase(0x115F, 0x1160)]
    [TestCase(0x17B4, 0x17B5)]
    [TestCase(0x180B, 0x180F)]
    [TestCase(0x200B, 0x200F)]
    [TestCase(0x202A, 0x202E)]
    [TestCase(0x2060, 0x206F)]
    [TestCase(0x2800, 0x2800)]
    [TestCase(0x3164, 0x3164)]
    [TestCase(0xFE00, 0xFE0F)]
    [TestCase(0xFEFF, 0xFEFF)]
    [TestCase(0xFFA0, 0xFFA0)]
    [TestCase(0xFFF0, 0xFFF8)]
    [TestCase(0x1BCA0, 0x1BCA3)]
    [TestCase(0x1D173, 0x1D17A)]
    [TestCase(0xE0000, 0xE0FFF)]
    public void WhatShowsNothing_IsWrittenAsItsNumber(int first, int last)
    {
        IEnumerable<int> shown = Enumerable.Range(first, last - first + 1)
            .Where(code => ServerWords.ForLog($"a{char.ConvertFromUtf32(code)}b") != $"a[U+{code:X4}]b");

        Assert.That(shown.Select(code => $"U+{code:X4}"), Is.Empty);
    }

    /// <summary>A letter, a mark on one, a sign and a face stay what they are.</summary>
    [TestCase(0x0041)]
    [TestCase(0x0301)]
    [TestCase(0x0634)]
    [TestCase(0x1100)]
    [TestCase(0x17B6)]
    [TestCase(0x2801)]
    [TestCase(0x6F22)]
    [TestCase(0xFFA1)]
    [TestCase(0xFFFD)]
    [TestCase(0x1F600)]
    public void WhatShows_IsLeftAsItIs(int code)
    {
        var text = $"a{char.ConvertFromUtf32(code)}b";

        Assert.That(ServerWords.ForLog(text), Is.EqualTo(text));
    }
}
