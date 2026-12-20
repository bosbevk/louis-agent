using System.Diagnostics.CodeAnalysis;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace LouisAgent.Core.Mcp.Credentials;

/// <summary>
/// The one key a person says a server must show: the SHA-256 of its certificate's public key, so a certificate renewed
/// on the same key still matches. It is written as 64 lowercase hex characters, the way a person copies it.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0146-a-server-is-trusted-by-its-pin-and-given-a-products-token.md">ADR 0146: a server is trusted by its pin and given a product's token</seealso>
internal sealed record CertificatePin
{
    /// <summary>How many characters a pin is written in: two hex characters for each byte of the hash.</summary>
    private const int Length = SHA256.HashSizeInBytes * 2;

    private CertificatePin(string value) => Value = value;

    /// <summary>The pin as a person writes it.</summary>
    public string Value { get; }

    /// <summary>The pin of the key this certificate shows.</summary>
    public static CertificatePin Of(X509Certificate2 certificate)
    {
        // The key with what kind of key it is, as the certificate holds it, and none of the certificate around it.
        byte[] key = certificate.PublicKey.ExportSubjectPublicKeyInfo();
        return new CertificatePin(Convert.ToHexStringLower(SHA256.HashData(key)));
    }

    /// <summary>Reads a pin a person wrote, in capitals or with space around it too.</summary>
    public static bool TryParse(string? written, [NotNullWhen(true)] out CertificatePin? pin)
    {
        string text = written?.Trim() ?? "";
        bool isPin = text.Length == Length && text.All(char.IsAsciiHexDigit);
        pin = isPin ? new CertificatePin(text.ToLowerInvariant()) : null;
        return isPin;
    }

    /// <summary>Reads a pin a person wrote, and refuses text that isn't one.</summary>
    /// <exception cref="FormatException">It isn't a pin.</exception>
    public static CertificatePin Parse(string written) =>
        TryParse(written, out CertificatePin? pin) ? pin : throw new FormatException();

    /// <summary>The pin as a person writes it, ready to copy.</summary>
    public override string ToString() => Value;
}
