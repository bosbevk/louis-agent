using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace LouisAgent.Core.Mcp.Tests.Servers.Credentials;

/// <summary>
/// Certificates a test makes for itself, signed by nobody but themselves and never kept in a file. A test that holds
/// on to the key can have it issued again, for another name or other days.
/// </summary>
internal static class MadeCertificate
{
    /// <summary>The name a certificate for this machine is made for.</summary>
    public const string ThisMachine = "CN=127.0.0.1";

    /// <summary>How long a new key is, in bits.</summary>
    private const int KeyBits = 2048;

    /// <summary>A new key, for a test that has more than one certificate made on it.</summary>
    public static RSA NewKey() => RSA.Create(KeyBits);

    /// <summary>A certificate for this machine on a key of its own, good from yesterday until tomorrow.</summary>
    public static X509Certificate2 OnANewKey()
    {
        using RSA key = NewKey();
        DateTimeOffset now = DateTimeOffset.UtcNow;
        return SignedWith(key, ThisMachine, now.AddDays(-1), now.AddDays(1));
    }

    /// <summary>A certificate on the key given, for the name and the days given.</summary>
    public static X509Certificate2 SignedWith(RSA key, string name, DateTimeOffset from, DateTimeOffset until)
    {
        var asked = new CertificateRequest(name, key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        using X509Certificate2 signed = asked.CreateSelfSigned(from, until);

        // Windows serves only a key it has been given as a file would give it.
        return X509CertificateLoader.LoadPkcs12(signed.Export(X509ContentType.Pkcs12), password: null);
    }
}
