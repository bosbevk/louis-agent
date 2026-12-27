using System.Security.Cryptography;
using System.Text;

namespace LouisAgent.Site.IntegrationTests.Deploy.Registry;

/// <summary>
/// One version of a website as our build stores it: a tag on an index, which points at the image and at the note on
/// how it was built. Each is known by its digest.
/// </summary>
public sealed record StoredVersion(string Tag)
{
    /// <summary>The manifest the tag is on.</summary>
    public string Index => DigestOf($"{Tag} index");

    /// <summary>The image the index points at.</summary>
    public string Image => DigestOf($"{Tag} image");

    /// <summary>The note on how it was built, which the index points at too.</summary>
    public string Attestation => DigestOf($"{Tag} attestation");

    /// <summary>The two untagged parts.</summary>
    public string[] Parts => [Image, Attestation];

    /// <summary>All three manifests.</summary>
    public string[] Digests => [Index, .. Parts];

    /// <summary>A whole digest, always the same for the same text.</summary>
    public static string DigestOf(string text) =>
        $"sha256:{Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)))}";
}
