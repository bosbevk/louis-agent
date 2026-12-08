using System.Text;
using LouisAgent.Core.Audit.Hashing;
using LouisAgent.Core.Config;

namespace LouisAgent.Core.Tests.Audit.Hashing;

/// <summary>
/// The key a record's values are hashed under: the one a host configured, else one made for this process and never
/// written. Its id names it on a line, and can never be taken for a value's hash or a piece of the key.
/// </summary>
public class AuditHashKeyTests
{
    /// <summary>A configured key of 32 bytes, each the same, base64 as the setting holds it.</summary>
    private static readonly byte[] KeyBytes = Enumerable.Repeat((byte)7, 32).ToArray();

    /// <summary>With no key set, every engine of the process hashes under the one key made for it.</summary>
    [Test]
    public void ABlankKey_GivesTheProcessKey_TheSameForEveryEngine()
    {
        var options = new AgentOptions { AuditHashKey = "  " };

        AuditHashKey first = AuditHashKey.Of(options);
        AuditHashKey second = AuditHashKey.Of(options);

        Assert.Multiple(() =>
        {
            Assert.That(first.Id, Is.EqualTo(AuditHashKey.Process.Id));
            Assert.That(second.Id, Is.EqualTo(first.Id));
            Assert.That(first.Source, Is.EqualTo(AuditHashKeySource.MadeForProcess));
        });
    }

    /// <summary>
    /// A configured key is its own: named apart from the process key, and the same value hashes differently under it,
    /// while under one key it always hashes alike.
    /// </summary>
    [Test]
    public void AConfiguredKey_HashesApartFromTheProcessKey_AndAlikeUnderItself()
    {
        AuditHashKey configured = Configured();
        byte[] value = "the same value"u8.ToArray();
        string underProcessKey = AuditHashKey.Process.Hash(value);

        Assert.Multiple(() =>
        {
            Assert.That(configured.Source, Is.EqualTo(AuditHashKeySource.Configured));
            Assert.That(configured.Id, Is.Not.EqualTo(AuditHashKey.Process.Id));
            Assert.That(configured.Hash(value), Is.Not.EqualTo(underProcessKey));
            Assert.That(configured.Hash(value), Is.EqualTo(Configured().Hash(value)));
            Assert.That(AuditHashKey.Process.Hash(value), Is.EqualTo(underProcessKey));
        });
    }

    /// <summary>A hash is 64 lower-case hex characters, and an id 16.</summary>
    [Test]
    public void AHashAndAnId_AreLowerCaseHex_OfTheirLengths() =>
        Assert.Multiple(() =>
        {
            Assert.That(Configured().Hash("x"u8), Does.Match("^[0-9a-f]{64}$"));
            Assert.That(Configured().Id, Does.Match("^[0-9a-f]{16}$"));
        });

    /// <summary>
    /// The id holds no 8-character piece of the key, and no value's hash starts with it, the labels' own text
    /// included, so a line's id can't be taken for a value or give the key away.
    /// </summary>
    [TestCase("")]
    [TestCase("audit hash key id")]
    [TestCase("audit argument values")]
    [TestCase("origin")]
    public void TheId_HoldsNoPieceOfTheKey_AndIsNoValuesHash(string value)
    {
        AuditHashKey configured = Configured();
        string keyHex = Convert.ToHexStringLower(KeyBytes);
        var pieces = Enumerable.Range(0, keyHex.Length - 7).Select(at => keyHex.Substring(at, 8));

        Assert.Multiple(() =>
        {
            Assert.That(pieces.Where(piece => configured.Id.Contains(piece)), Is.Empty);
            Assert.That(configured.Hash(Encoding.UTF8.GetBytes(value)), Does.Not.StartWith(configured.Id));
        });
    }

    /// <summary>The key the tests configure, read from its setting as a host reads it.</summary>
    private static AuditHashKey Configured() =>
        AuditHashKey.Of(new AgentOptions { AuditHashKey = Convert.ToBase64String(KeyBytes) });
}
