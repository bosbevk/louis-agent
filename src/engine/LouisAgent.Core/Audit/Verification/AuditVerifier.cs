using LouisAgent.Core.Audit.Files.Segments;
using LouisAgent.Core.Audit.Integrity;
using LouisAgent.Core.Audit.Integrity.Reading;

namespace LouisAgent.Core.Audit.Verification;

/// <summary>
/// Checks an audit folder's record as it is on the disk: every line read strictly from its exact bytes, each one
/// carrying the chain on from the line before, across the months in their order.
/// </summary>
public static class AuditVerifier
{
    /// <summary>The verdict on the folder's whole record, naming the first place its chain breaks.</summary>
    public static AuditVerdict Verify(string folder)
    {
        long lines = 0;
        ChainTip end = ChainTip.Start;
        TornTail? tear = null;

        foreach (string file in AuditSegments.All(folder))
        {
            string name = Path.GetFileName(file);
            foreach (FileLine line in AuditFileLines.Of(file))
            {
                // A torn line is only the record's end: any line after it means the chain went on past a tear.
                if (tear is not null) return new AuditVerdict(lines, end, TornInside(tear, end), Tear: null);

                if (!line.Whole)
                {
                    tear = new TornTail(name, line.Number, line.Offset, line.Bytes.Length);
                    continue;
                }

                if (BreakAt(name, line, end, out AuditLine? read) is { } broken)
                    return new AuditVerdict(lines, end, broken, Tear: null);

                end = read!.Tip;
                lines++;
            }
        }

        return new AuditVerdict(lines, end, Break: null, tear);
    }

    // The line must read whole, carry the next sequence, and name the hash of the line before it.
    private static ChainBreak? BreakAt(string file, FileLine line, ChainTip end, out AuditLine? read)
    {
        long due = end.NextSequence;
        if (!AuditEnvelope.TryRead(line.Bytes, out read, out EnvelopeProblem? problem))
            return new ChainBreak(file, line.Number, due, ChainProblem.LineUnreadable, problem);
        if (read.Envelope.Sequence != due)
            return new ChainBreak(file, line.Number, due, ChainProblem.SequenceNotNext, Envelope: null);
        if (read.Envelope.Previous != end.Hash)
            return new ChainBreak(file, line.Number, due, ChainProblem.PreviousNotTheLineBefore, Envelope: null);

        return null;
    }

    // The tear itself is where the chain breaks, at the sequence it would have carried.
    private static ChainBreak TornInside(TornTail tear, ChainTip end) =>
        new(tear.File, tear.Line, end.NextSequence, ChainProblem.TornInside, Envelope: null);
}
