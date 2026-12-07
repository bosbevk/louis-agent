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
    private static ReadOnlySpan<byte> Label => "LouisAgent.Audit.Chain.v1\n"u8;

    /// <summary>The hash of a line's covered bytes, exactly as they were written.</summary>
    public static string Of(ReadOnlySpan<byte> covered)
    {
        using var sha = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        sha.AppendData(Label);
        sha.AppendData(covered);
        return Convert.ToHexStringLower(sha.GetHashAndReset());
    }

    /// <summary>Whether a text is written as a hash is: 64 lowercase hex characters.</summary>
    public static bool IsHash(string? text) =>
        text is { Length: Length } &&
        text.All(character => char.IsAsciiDigit(character) || character is >= 'a' and <= 'f');
}
