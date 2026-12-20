using System.Diagnostics.CodeAnalysis;
using System.Net.Security;
using System.Security.Cryptography.X509Certificates;
using LouisAgent.Core.Mcp.Credentials;

namespace LouisAgent.Core.Mcp.Connecting.Checks;

/// <summary>
/// Decides, on every new connection, whether the certificate a server shows is trusted: with pins set, only a key one
/// of them names is, whoever vouched for it; with none, the usual validation decides. It remembers the pin it saw when
/// it refused, so a person can be told what to copy.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0146-a-server-is-trusted-by-its-pin-and-given-a-products-token.md">ADR 0146: a server is trusted by its pin and given a product's token</seealso>
internal sealed class CertificatePinCheck(IReadOnlyList<CertificatePin> pins)
{
    private long _refusals;
    private CertificatePin? _seen;

    /// <summary>Whether a person set pins for this server, so a pin is all it trusts.</summary>
    public bool IsPinned => pins.Count > 0;

    /// <summary>How many certificates it has refused, for telling later whether it refused one since.</summary>
    public long Refusals => Interlocked.Read(ref _refusals);

    /// <summary>Whether the certificate a server showed is trusted, as .NET's callback asks.</summary>
    public bool Accepts(object sender, X509Certificate? certificate, X509Chain? chain, SslPolicyErrors errors)
    {
        // A pin set is the only trust: the chain, the name and the dates count for nothing, for or against.
        if (IsPinned ? Matches(certificate) : errors == SslPolicyErrors.None) return true;

        Refuse(certificate);
        return false;
    }

    /// <summary>Whether it refused a certificate since it had refused this many, and the pin that one showed.</summary>
    public bool TryFindRefusedSince(long refusals, [NotNullWhen(true)] out CertificatePin? seen)
    {
        seen = Refusals == refusals ? null : Volatile.Read(ref _seen);
        return seen is not null;
    }

    /// <summary>Whether the server showed a certificate whose key one of the pins names.</summary>
    private bool Matches(X509Certificate? certificate) => certificate is not null && pins.Contains(PinOf(certificate));

    /// <summary>Keeps the pin of a refused certificate, or none when the server showed none.</summary>
    private void Refuse(X509Certificate? certificate)
    {
        // The pin first, then the count, so whoever sees the count go up reads this pin.
        Volatile.Write(ref _seen, certificate is null ? null : PinOf(certificate));
        Interlocked.Increment(ref _refusals);
    }

    /// <summary>The pin of the key a certificate shows, in whichever of .NET's two types it came.</summary>
    private static CertificatePin PinOf(X509Certificate certificate)
    {
        if (certificate is X509Certificate2 whole) return CertificatePin.Of(whole);

        using X509Certificate2 read = X509CertificateLoader.LoadCertificate(certificate.GetRawCertData());
        return CertificatePin.Of(read);
    }
}
