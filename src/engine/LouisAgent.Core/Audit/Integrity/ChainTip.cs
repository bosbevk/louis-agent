namespace LouisAgent.Core.Audit.Integrity;

/// <summary>Where a chain ends: its last line's sequence and hash, which the next line carries on from.</summary>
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
}
