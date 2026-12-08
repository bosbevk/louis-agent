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
        List<(TornBytes Bytes, TornTail Where)> torn = [];

        foreach (string file in AuditSegments.All(folder))
        {
            string name = Path.GetFileName(file);
            bool holdsAny = false;
            foreach (FileLine line in AuditFileLines.Of(file))
            {
                holdsAny = true;
                if (!line.Whole)
                {
                    torn.Add(TearOf(name, line));
                    continue;
                }

                if (BreakAt(name, line, end, torn.Select(tear => tear.Bytes), out AuditLine? read) is { } broken)
                    return new AuditVerdict(lines, end, broken, Tear: null);

                torn.Clear();
                end = read!.Tip;
                lines++;
            }

            // A segment cut off before it held a byte is torn too: nothing, at its start.
            if (!holdsAny) torn.Add(TearOf(name, new FileLine(1, 0, [], Whole: false)));
        }

        return new AuditVerdict(lines, end, Break: null, torn.Count == 0 ? null : torn[0].Where);
    }

    // The line must read whole, carry the next sequence, name the hash of the line before it, and name exactly the
    // torn bytes since that line, oldest first.
    private static ChainBreak? BreakAt(string file, FileLine line, ChainTip end, IEnumerable<TornBytes> torn,
        out AuditLine? read)
    {
        long due = end.NextSequence;
        if (!AuditEnvelope.TryRead(line.Bytes, out read, out EnvelopeProblem? problem))
            return new ChainBreak(file, line.Number, due, ChainProblem.LineUnreadable, problem);
        if (read.Envelope.Sequence != due)
            return new ChainBreak(file, line.Number, due, ChainProblem.SequenceNotNext, Envelope: null);
        if (read.Envelope.Previous != end.Hash)
            return new ChainBreak(file, line.Number, due, ChainProblem.PreviousNotTheLineBefore, Envelope: null);
        if (!read.Envelope.Torn.SequenceEqual(torn))
            return new ChainBreak(file, line.Number, due, ChainProblem.TornNotNamed, Envelope: null);

        return null;
    }

    // The torn bytes as a line must name them, and where they are, for a reader.
    private static (TornBytes Bytes, TornTail Where) TearOf(string file, FileLine line) =>
        (TornBytes.Of(file, line.Offset, line.Bytes),
            new TornTail(file, line.Number, line.Offset, line.Bytes.Length));
}
