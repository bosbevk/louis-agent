using System.Security.Cryptography;
using System.Text;
using LouisAgent.Core.Audit.Integrity;

namespace LouisAgent.Core.Tests.Audit.Integrity;

/// <summary>
/// The hash that chains the audit record: SHA-256 over a fixed label and a line's bytes, as 64 lowercase hex
/// characters, so the same bytes hashed for any other purpose never give a line's hash.
/// </summary>
public class ChainHashTests
{
    /// <summary>The label is in every hash, and the encoding is pinned, since a change breaks every chain.</summary>
    [Test]
    public void TheLabel_IsInTheHash_AndTheEncodingIsPinned()
    {
        byte[] covered = "{\"v\":1}"u8.ToArray();
        byte[] labelled = [.. "LouisAgent.Audit.Chain.v1\n"u8, .. covered];

        Assert.Multiple(() =>
        {
            Assert.That(ChainHash.Of(covered), Is.EqualTo(Convert.ToHexStringLower(SHA256.HashData(labelled))));
            Assert.That(ChainHash.Of(covered), Is.Not.EqualTo(Convert.ToHexStringLower(SHA256.HashData(covered))));
        });
    }

    /// <summary>A hash is 64 lowercase hex characters, and nothing else passes for one.</summary>
    [TestCase("0000000000000000000000000000000000000000000000000000000000000000", true)]
    [TestCase("9b1f00000000000000000000000000000000000000000000000000000000abcd", true)]
    [TestCase("9B1F00000000000000000000000000000000000000000000000000000000ABCD", false)]
    [TestCase("000000000000000000000000000000000000000000000000000000000000000", false)]
    [TestCase("00000000000000000000000000000000000000000000000000000000000000000", false)]
    [TestCase("g000000000000000000000000000000000000000000000000000000000000000", false)]
    [TestCase("", false)]
    [TestCase(null, false)]
    public void AHash_IsSixtyFourLowercaseHexCharacters(string? text, bool isHash) =>
        Assert.That(ChainHash.IsHash(text), Is.EqualTo(isHash));

    /// <summary>A chain starts before its first line, with sequence 0 and a hash of zeros.</summary>
    [Test]
    public void TheStart_IsSequenceZero_AndAHashOfZeros()
    {
        Assert.Multiple(() =>
        {
            Assert.That(ChainTip.Start.Sequence, Is.Zero);
            Assert.That(ChainTip.Start.Hash, Is.EqualTo(new string('0', 64)));
            Assert.That(ChainHash.IsHash(ChainTip.Start.Hash), Is.True);
        });
    }

    /// <summary>The bytes of a text, as a line holds them.</summary>
    internal static byte[] Utf8(string text) => Encoding.UTF8.GetBytes(text);
}
