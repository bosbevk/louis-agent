namespace LouisAgent.Core.Audit.Integrity;

/// <summary>
/// Where a chain ends: its last line's sequence and hash, which the next line carries on from, and any torn bytes
/// after it, which the next line names.
/// </summary>
/// <param name="Sequence">The last line's sequence number, counted from 1.</param>
/// <param name="Hash">The last line's hash.</param>
public sealed record ChainTip(long Sequence, string Hash)
{
    /// <summary>
    /// Before the first line: sequence 0, and a hash of zeros that the first line names as the one before it.
    /// </summary>
    public static readonly ChainTip Start = new(0, new string('0', ChainHash.Length));

    /// <summary>The sequence the next line carries.</summary>
    public long NextSequence => Sequence + 1;

    /// <summary>The torn bytes after the last line, oldest first, which the next line must name.</summary>
    public IReadOnlyList<TornBytes> Torn { get; init; } = [];

    /// <summary>Two ends are the same when their sequence, their hash and every torn bytes after them are.</summary>
    public bool Equals(ChainTip? other) =>
        other is not null && Sequence == other.Sequence && Hash == other.Hash && Torn.SequenceEqual(other.Torn);

    /// <inheritdoc />
    public override int GetHashCode() => HashCode.Combine(Sequence, Hash, Torn.Count);
}
