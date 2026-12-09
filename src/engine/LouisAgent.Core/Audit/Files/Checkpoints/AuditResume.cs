using LouisAgent.Core.Audit.Files.Segments;
using LouisAgent.Core.Audit.Integrity;

namespace LouisAgent.Core.Audit.Files.Checkpoints;

/// <summary>A position in the record whose sequence and hash are verified before recovery skips earlier bytes.</summary>
internal sealed record AuditResume(string Segment, long Offset, long Sequence, string Hash, bool After)
{
    /// <summary>Checks the checkpoint line and returns the byte to resume from.</summary>
    public long? Resolve(IReadOnlyList<string> segments)
    {
        string? path = segments.FirstOrDefault(segment => Path.GetFileName(segment) == Segment);
        if (path is null || Offset < 0 || !ChainHash.IsHash(Hash)) return null;
        FileLine? line = AuditFileLines.From(path, Offset).FirstOrDefault();
        if (line is not { Whole: true } ||
            !AuditEnvelope.TryRead(line.Bytes, out AuditLine? read, out _) ||
            read.Envelope.Sequence != Sequence || read.Tip.Hash != Hash) return null;
        return After ? Offset + line.Bytes.Length + 1 : Offset;
    }
}
