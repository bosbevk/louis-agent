using System.Text.RegularExpressions;
using LouisAgent.Core.Config.Settings.Agent;
using Microsoft.Extensions.Options;

namespace LouisAgent.Core.Tests.Config.Settings.Agent;

/// <summary>
/// <c>Agent:AuditHashKey</c> is base64 of 32 to 64 bytes, or none: a key that is set but can't be used stops the
/// host at start, naming the setting and never any part of the key.
/// </summary>
public partial class AuditHashKeySettingTests
{
    /// <summary>
    /// A key too short, too long, or not base64 stops the start, naming the setting and none of the key.
    /// </summary>
    [TestCase(31)]
    [TestCase(65)]
    [TestCase(-1)]
    public void AKeyThatCantBeUsed_StopsTheStart_NamingTheSettingAndNoneOfTheKey(int bytes)
    {
        string setting = bytes < 0 ? "not base64, this key!" : Key(bytes);

        var error = Assert.Throws<OptionsValidationException>(() =>
            BoundSettings.Agent(("AuditHashKey", setting)))!;

        Assert.Multiple(() =>
        {
            Assert.That(error.Message, Does.Contain("Agent:AuditHashKey"));
            Assert.That(PiecesOf(setting).Where(TextOf(error).Contains), Is.Empty);
        });
    }

    /// <summary>A key of 32 bytes and one of 64 are taken as they are.</summary>
    [TestCase(32)]
    [TestCase(64)]
    public void AKeyOf32To64Bytes_IsTaken(int bytes) =>
        Assert.That(BoundSettings.Agent(("AuditHashKey", Key(bytes))).AuditHashKey, Is.EqualTo(Key(bytes)));

    /// <summary>A blank key is no key, and the host starts.</summary>
    [Test]
    public void ABlankKey_IsNone() =>
        Assert.That(BoundSettings.Agent(("AuditHashKey", "  ")).AuditHashKey, Is.Null);

    /// <summary>A key decoded from its setting is its bytes, and one that can't be used gives none.</summary>
    [Test]
    public void TryRead_GivesTheKeysBytes_OnlyForAKeyThatCanBeUsed() =>
        Assert.Multiple(() =>
        {
            Assert.That(AuditHashKeySetting.TryRead(Key(40), out byte[] key) ? key.Length : 0, Is.EqualTo(40));
            Assert.That(AuditHashKeySetting.TryRead(Key(31), out byte[] none) ? none.Length : -1, Is.EqualTo(-1));
            Assert.That(none, Is.Empty);
        });

    /// <summary>A key of this many bytes, as its setting holds it.</summary>
    private static string Key(int bytes) =>
        Convert.ToBase64String(Enumerable.Range(1, bytes).Select(at => (byte)(at * 37)).ToArray());

    /// <summary>Every 8-character piece of the setting, its letters and digits only.</summary>
    private static IEnumerable<string> PiecesOf(string setting)
    {
        string plain = NotALetterOrDigit().Replace(setting, "");
        return Enumerable.Range(0, Math.Max(0, plain.Length - 7)).Select(at => plain.Substring(at, 8));
    }

    /// <summary>A character neither a letter nor a digit, as <c>+</c> or <c>=</c>; not <c>a</c> or <c>7</c>.</summary>
    [GeneratedRegex("[^A-Za-z0-9]", RegexOptions.NonBacktracking)]
    private static partial Regex NotALetterOrDigit();

    /// <summary>The error's text and every inner one's, as a log would show them.</summary>
    private static string TextOf(Exception error) =>
        error.InnerException is null ? error.ToString() : $"{error}\n{TextOf(error.InnerException)}";
}
