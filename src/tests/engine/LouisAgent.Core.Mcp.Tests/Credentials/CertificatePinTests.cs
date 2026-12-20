using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using LouisAgent.Core.Mcp.Credentials;
using LouisAgent.Core.Mcp.Tests.Servers.Credentials;

namespace LouisAgent.Core.Mcp.Tests.Credentials;

/// <summary>
/// A pin is the key's hash, never the certificate's, so the same key issued again keeps its pin and another key never
/// has it. A person reads it back the way the hash of a server's tools is read: in capitals or with space around too.
/// </summary>
public class CertificatePinTests
{
    /// <summary>A pin as a person might have written it, from no certificate in particular.</summary>
    private const string Written = "9f86d081884c7d659a2feaa0c55ad015a3bf4f1b2b0b822cd15d6c15b0f00a08";

    /// <summary>The days the certificates of these tests are good for, fixed so no test hangs on the clock.</summary>
    private static readonly DateTimeOffset From = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    /// <summary>The pin is the SHA-256 of the key's SubjectPublicKeyInfo, worked out here from the key alone.</summary>
    [Test]
    public void APin_IsTheHashOfTheKey()
    {
        using RSA key = MadeCertificate.NewKey();
        using X509Certificate2 certificate = Signed(key, MadeCertificate.ThisMachine, From);

        string ofTheKey = Convert.ToHexStringLower(SHA256.HashData(key.ExportSubjectPublicKeyInfo()));

        Assert.That(CertificatePin.Of(certificate).Value, Is.EqualTo(ofTheKey));
    }

    /// <summary>
    /// A certificate issued again on the same key, for another name and other days, has the same pin.
    /// </summary>
    [Test]
    public void TheSameKeyIssuedAgain_HasTheSamePin()
    {
        using RSA key = MadeCertificate.NewKey();
        using X509Certificate2 first = Signed(key, MadeCertificate.ThisMachine, From);
        using X509Certificate2 renewed = Signed(key, "CN=gate.local", From.AddYears(1));

        Assert.That(CertificatePin.Of(renewed), Is.EqualTo(CertificatePin.Of(first)));
    }

    /// <summary>Another key has another pin, though the certificate is for the same name and the same days.</summary>
    [Test]
    public void AnotherKey_HasAnotherPin()
    {
        using RSA key = MadeCertificate.NewKey();
        using RSA another = MadeCertificate.NewKey();
        using X509Certificate2 first = Signed(key, MadeCertificate.ThisMachine, From);
        using X509Certificate2 second = Signed(another, MadeCertificate.ThisMachine, From);

        Assert.That(CertificatePin.Of(second), Is.Not.EqualTo(CertificatePin.Of(first)));
    }

    /// <summary>A pin prints as 64 lowercase hex characters, and that text reads back as the same pin.</summary>
    [Test]
    public void APinsPrintedText_ReadsBackAsTheSamePin()
    {
        using X509Certificate2 certificate = MadeCertificate.OnANewKey();
        CertificatePin pin = CertificatePin.Of(certificate);

        bool read = CertificatePin.TryParse(pin.ToString(), out CertificatePin? again);

        Assert.Multiple(() =>
        {
            Assert.That(pin.ToString(), Does.Match("^[0-9a-f]{64}$"));
            Assert.That(read, Is.True);
            Assert.That(again, Is.EqualTo(pin));
        });
    }

    /// <summary>A person may copy it in capitals and with space around it, and it reads as the same pin.</summary>
    [TestCase("{0}")]
    [TestCase("  {0}\r\n")]
    [TestCase("\t{0} ")]
    public void WhatAPersonWrote_ReadsWithoutSpacesAndCapitals(string written)
    {
        string small = written.Replace("{0}", Written);
        string large = written.Replace("{0}", Written.ToUpperInvariant());

        bool readSmall = CertificatePin.TryParse(small, out CertificatePin? fromSmall);
        bool readLarge = CertificatePin.TryParse(large, out CertificatePin? fromLarge);

        Assert.Multiple(() =>
        {
            Assert.That(readSmall && readLarge, Is.True);
            Assert.That(fromSmall?.Value, Is.EqualTo(Written));
            Assert.That(fromLarge?.Value, Is.EqualTo(Written));
        });
    }

    /// <summary>Any other way of writing a key's hash, or text that is no pin at all, is refused.</summary>
    [TestCaseSource(nameof(NoPins))]
    public void TextThatIsNoPin_IsRefused(string? written)
    {
        bool read = CertificatePin.TryParse(written, out CertificatePin? pin);

        Assert.Multiple(() =>
        {
            Assert.That(read, Is.False);
            Assert.That(pin, Is.Null);
        });
    }

    /// <summary>A pin read where it must be one gives the same pin as a try does.</summary>
    [Test]
    public void APinParsed_IsThePinItWrites()
    {
        CertificatePin.TryParse(Written, out CertificatePin? tried);

        Assert.That(CertificatePin.Parse($" {Written.ToUpperInvariant()} "), Is.EqualTo(tried));
    }

    /// <summary>Text that is no pin, read where it must be one, is refused as text in the wrong form.</summary>
    [Test]
    public void TextThatIsNoPin_Parsed_IsRefused() =>
        Assert.That(() => CertificatePin.Parse($"{Written}0"), Throws.TypeOf<FormatException>());

    /// <summary>Texts that hold a pin's bytes in another form, or nearly a pin, or nothing.</summary>
    private static IEnumerable<TestCaseData> NoPins()
    {
        byte[] bytes = Convert.FromHexString(Written);
        string base64 = Convert.ToBase64String(bytes);

        yield return NoPin("WithColons", string.Join(':', bytes.Select(one => one.ToString("X2"))));
        yield return NoPin("InBase64", base64);
        yield return NoPin("WithAPrefix", $"sha256/{base64}");
        yield return NoPin("OneTooLong", $"{Written}0");
        yield return NoPin("OneTooShort", Written[..^1]);
        yield return NoPin("WithASpaceInside", $"{Written[..32]} {Written[32..]}");
        yield return NoPin("NotHex", new string('g', Written.Length));
        yield return NoPin("Empty", "");
        yield return NoPin("OnlySpace", "   ");
        yield return NoPin("Null", null);
    }

    /// <summary>One text that is no pin, under a name of its own.</summary>
    private static TestCaseData NoPin(string name, string? written) =>
        new TestCaseData(written).SetName($"TextThatIsNoPin_IsRefused_{name}");

    /// <summary>A certificate on this key, for this name, good for a year from the day given.</summary>
    private static X509Certificate2 Signed(RSA key, string name, DateTimeOffset from) =>
        MadeCertificate.SignedWith(key, name, from, from.AddYears(1));
}
