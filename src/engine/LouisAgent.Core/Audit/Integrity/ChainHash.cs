using System.Security.Cryptography;

namespace LouisAgent.Core.Audit.Integrity;

/// <summary>
/// The hash that chains the audit record's lines: SHA-256 over a line's bytes from its first brace to the end of its
/// record, written as 64 lowercase hex characters.
/// </summary>
public static class ChainHash
{
    /// <summary>How many characters a hash is written in.</summary>
    public const int Length = 64;

    // Says the bytes are an audit line, so the same bytes hashed for any other purpose never give a line's hash.
    private static ReadOnlySpan<byte> LineLabel => "LouisAgent.Audit.Chain.v1\n"u8;

    // Says the bytes are torn ones a line names, so they never hash as a line, nor a line as them.
    private static ReadOnlySpan<byte> TornLabel => "LouisAgent.Audit.Torn.v1\n"u8;

    /// <summary>The hash of a line's covered bytes, exactly as they were written.</summary>
    public static string Of(ReadOnlySpan<byte> covered) => Hash(LineLabel, covered);

    /// <summary>The hash of torn bytes, exactly as they lie in their segment.</summary>
    public static string OfTorn(ReadOnlySpan<byte> torn) => Hash(TornLabel, torn);

    // SHA-256 over the label and then the bytes.
    private static string Hash(ReadOnlySpan<byte> label, ReadOnlySpan<byte> bytes)
    {
        using var sha = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        sha.AppendData(label);
        sha.AppendData(bytes);
        return Convert.ToHexStringLower(sha.GetHashAndReset());
    }

    /// <summary>Whether a text is written as a hash is: 64 lowercase hex characters.</summary>
    public static bool IsHash(string? text) =>
        text is { Length: Length } &&
        text.All(character => char.IsAsciiDigit(character) || character is >= 'a' and <= 'f');
}
