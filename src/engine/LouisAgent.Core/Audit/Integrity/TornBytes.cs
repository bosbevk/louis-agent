namespace LouisAgent.Core.Audit.Integrity;

/// <summary>Bytes a cut-off write left at a segment's end, which the next whole line names.</summary>
/// <param name="File">The segment they end, by its name in the audit folder.</param>
/// <param name="Offset">Where they start in it.</param>
/// <param name="Length">How many there are, which may be none.</param>
/// <param name="Hash">Their hash.</param>
public sealed record TornBytes(string File, long Offset, int Length, string Hash)
{
    /// <summary>The torn bytes as they lie in their segment, hashed.</summary>
    public static TornBytes Of(string file, long offset, ReadOnlySpan<byte> bytes) =>
        new(file, offset, bytes.Length, ChainHash.OfTorn(bytes));
}
