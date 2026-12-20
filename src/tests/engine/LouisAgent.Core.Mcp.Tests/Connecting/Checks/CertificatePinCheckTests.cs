using System.Net.Security;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using LouisAgent.Core.Mcp.Connecting.Checks;
using LouisAgent.Core.Mcp.Credentials;
using LouisAgent.Core.Mcp.Tests.Servers.Credentials;

namespace LouisAgent.Core.Mcp.Tests.Connecting.Checks;

/// <summary>
/// With pins set, a key one of them names is trusted whatever the certificate's chain, name or dates say, and no other
/// key is, even one an authority vouched for. With none, the usual validation decides. Either way a refusal remembers
/// the pin the server showed.
/// </summary>
public class CertificatePinCheckTests
{
    /// <summary>Every error the usual validation can find in a certificate that was shown.</summary>
    private const SslPolicyErrors ChainAndName =
        SslPolicyErrors.RemoteCertificateChainErrors | SslPolicyErrors.RemoteCertificateNameMismatch;

    private X509Certificate2 _shown = null!;
    private X509Certificate2 _other = null!;

    /// <summary>The certificate a server shows, and another on a key of its own.</summary>
    [SetUp]
    public void MakeCertificates()
    {
        _shown = MadeCertificate.OnANewKey();
        _other = MadeCertificate.OnANewKey();
    }

    /// <summary>Lets the certificates go.</summary>
    [TearDown]
    public void LetThemGo()
    {
        _shown.Dispose();
        _other.Dispose();
    }

    /// <summary>A key its pin names is trusted, though nobody vouched for it and it names another server.</summary>
    [Test]
    public void AMatchingKey_IsTrusted_WhateverTheChainAndTheNameSay() =>
        Assert.That(PinnedTo(_shown).Accepts(this, _shown, null, ChainAndName), Is.True);

    /// <summary>A certificate whose days are over is trusted while its key matches.</summary>
    [Test]
    public void AnExpiredCertificate_WithAMatchingKey_IsTrusted()
    {
        using RSA key = MadeCertificate.NewKey();
        var from = new DateTimeOffset(2020, 1, 1, 0, 0, 0, TimeSpan.Zero);
        using X509Certificate2 expired = MadeCertificate.SignedWith(key, MadeCertificate.ThisMachine, from,
            from.AddYears(1));

        Assert.That(PinnedTo(expired).Accepts(this, expired, null, ChainAndName), Is.True);
    }

    /// <summary>Another key is refused, even when the usual validation found nothing wrong with it.</summary>
    [Test]
    public void AnotherKey_IsRefused_EvenWhenAnAuthorityVouchedForIt() =>
        Assert.That(PinnedTo(_other).Accepts(this, _shown, null, SslPolicyErrors.None), Is.False);

    /// <summary>A server that shows no certificate is refused.</summary>
    [Test]
    public void NoCertificate_IsRefused() =>
        Assert.That(PinnedTo(_shown).Accepts(this, null, null, SslPolicyErrors.RemoteCertificateNotAvailable),
            Is.False);

    /// <summary>The second of two pins is trusted as the first is, so a key can be rotated.</summary>
    [Test]
    public void ASecondPin_IsTrustedToo()
    {
        var check = new CertificatePinCheck([CertificatePin.Of(_other), CertificatePin.Of(_shown)]);

        Assert.That(check.Accepts(this, _shown, null, ChainAndName), Is.True);
    }

    /// <summary>With no pin, a certificate is trusted exactly when the usual validation found nothing wrong.</summary>
    [TestCase(SslPolicyErrors.None, true)]
    [TestCase(SslPolicyErrors.RemoteCertificateChainErrors, false)]
    [TestCase(SslPolicyErrors.RemoteCertificateNameMismatch, false)]
    public void WithNoPin_TheUsualValidationDecides(SslPolicyErrors errors, bool isTrusted) =>
        Assert.That(new CertificatePinCheck([]).Accepts(this, _shown, null, errors), Is.EqualTo(isTrusted));

    /// <summary>A refusal remembers the pin of the key the server showed, pinned or not.</summary>
    [TestCase(true)]
    [TestCase(false)]
    public void ARefusal_RemembersThePinSeen(bool pinned)
    {
        CertificatePinCheck check = pinned ? PinnedTo(_other) : new CertificatePinCheck([]);
        long before = check.Refusals;

        check.Accepts(this, _shown, null, SslPolicyErrors.RemoteCertificateChainErrors);

        bool found = check.TryFindRefusedSince(before, out CertificatePin? seen);
        Assert.Multiple(() =>
        {
            Assert.That(found, Is.True);
            Assert.That(seen, Is.EqualTo(CertificatePin.Of(_shown)));
        });
    }

    /// <summary>A certificate that was trusted is no refusal, and one before it isn't found as one since.</summary>
    [Test]
    public void ATrustedCertificate_IsNoRefusal()
    {
        CertificatePinCheck check = PinnedTo(_shown);
        check.Accepts(this, _other, null, SslPolicyErrors.None);
        long before = check.Refusals;

        check.Accepts(this, _shown, null, SslPolicyErrors.None);

        Assert.That(check.TryFindRefusedSince(before, out _), Is.False);
    }

    /// <summary>A check whose one pin is the key of this certificate.</summary>
    private static CertificatePinCheck PinnedTo(X509Certificate2 certificate) =>
        new([CertificatePin.Of(certificate)]);
}
