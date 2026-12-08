namespace LouisAgent.Core.Audit.Integrity;

/// <summary>One line of the audit record, as it was written or read: its envelope and its exact bytes.</summary>
/// <param name="Envelope">The line's version, sequence, previous hash and hash.</param>
/// <param name="Bytes">The line's bytes, without the newline that ends it in the file.</param>
/// <param name="Record">Where the record's own bytes lie in the line.</param>
public sealed record AuditLine(AuditEnvelope Envelope, byte[] Bytes, Range Record)
{
    /// <summary>The record's bytes, exactly as the line holds them.</summary>
    public ReadOnlySpan<byte> RecordBytes => Bytes.AsSpan(Record);

    /// <summary>Where the chain ends once this line is in it.</summary>
    public ChainTip Tip => new(Envelope.Sequence, Envelope.Hash);
}
