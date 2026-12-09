using LouisAgent.Abstractions.Messages;
using LouisAgent.Core.Audit.Files;
using LouisAgent.Core.Audit.Files.Checkpoints;
using LouisAgent.Core.Audit.Files.Segments;
using LouisAgent.Core.Audit.Messages;
using LouisAgent.Core.Audit.Messages.Holes.Folders;
using LouisAgent.Core.Audit.Integrity;
using LouisAgent.Core.Audit.Integrity.Reading;
using LouisAgent.Core.Audit.Records;

namespace LouisAgent.Core.Audit.Verification;

/// <summary>
/// Checks an audit folder's record as it is on the disk: every line and its record read strictly from its exact
/// bytes, each one carrying the chain on from the line before, across the months in their order.
/// </summary>
public static class AuditVerifier
{
    /// <summary>
    /// The verdict on the audit folder's whole record of this format, naming the first place its chain breaks. A
    /// folder holding no record of it is refused, never called intact.
    /// </summary>
    public static AuditVerdict Verify(string audit)
    {
        long lines = 0;
        List<string> segments = SegmentsIn(audit, out AuditRetention? anchor);
        ChainTip end = anchor?.Tip ?? ChainTip.Start;
        var writers = new WriterTally();
        List<(TornBytes Bytes, TornTail Where)> torn = [];

        foreach (string file in segments)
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

                if (BreakAt(name, line, end, torn.Select(tear => tear.Bytes), out AuditLine? read,
                        out AuditEvent? record) is { } broken)
                    return new AuditVerdict(lines, end, broken, Tear: null)
                    {
                        Writers = writers.Lines,
                        RetainedFromSequence = anchor?.Tip.NextSequence
                    };

                torn.Clear();
                end = read!.Tip;
                lines++;
                writers.Count(record!);
            }

            // A segment cut off before it held a byte is torn too: nothing, at its start.
            if (!holdsAny) torn.Add(TearOf(name, new FileLine(1, 0, [], Whole: false)));
        }

        return new AuditVerdict(lines, end, Break: null, torn.Count == 0 ? null : torn[0].Where)
        {
            Writers = writers.Lines,
            RetainedFromSequence = anchor?.Tip.NextSequence
        };
    }

    // The format's folder's segments, read only once the folder is no link, is there and holds one: the verdict is
    // only ever about files inside the folder given.
    private static List<string> SegmentsIn(string audit, out AuditRetention? anchor)
    {
        string format = AuditFormat.FolderIn(audit);
        AuditFolder.RefuseLinks(format);
        if (!Directory.Exists(format))
        {
            var missing = new FormatFolderMissingHoles(AuditFolder.FullPath(audit), AuditFormat.Folder);
            throw new InvalidOperationException(MessageText.Format(AuditErrorMessage.FormatFolderMissing, missing));
        }

        List<string> segments = AuditRetention.Segments(format, out anchor);
        if (segments.Count > 0) return segments;

        var empty = new FormatFolderEmptyHoles(format);
        throw new InvalidOperationException(MessageText.Format(AuditErrorMessage.FormatFolderEmpty, empty));
    }

    // The line must read whole, carry the next sequence, name the hash of the line before it, name exactly the torn
    // bytes since that line, oldest first, and hold a record the one strict reader reads.
    private static ChainBreak? BreakAt(string file, FileLine line, ChainTip end, IEnumerable<TornBytes> torn,
        out AuditLine? read, out AuditEvent? record)
    {
        long due = end.NextSequence;
        record = null;
        if (!AuditEnvelope.TryRead(line.Bytes, out read, out EnvelopeProblem? problem))
            return new ChainBreak(file, line.Number, due, ChainProblem.LineUnreadable, problem);
        if (read.Envelope.Sequence != due)
            return new ChainBreak(file, line.Number, due, ChainProblem.SequenceNotNext, Envelope: null);
        if (read.Envelope.Previous != end.Hash)
            return new ChainBreak(file, line.Number, due, ChainProblem.PreviousNotTheLineBefore, Envelope: null);
        if (!read.Envelope.Torn.SequenceEqual(torn))
            return new ChainBreak(file, line.Number, due, ChainProblem.TornNotNamed, Envelope: null);
        if (!AuditEventReader.TryRead(read.RecordBytes, out record, out string? reason))
            return new ChainBreak(file, line.Number, due, ChainProblem.RecordUnreadable, Envelope: null)
            {
                Reason = reason
            };

        return null;
    }

    /// <summary>
    /// Counts each line under its writer and the claim that writer had stated by then, keeping the order each pair
    /// first appears in.
    /// </summary>
    private sealed class WriterTally
    {
        private readonly Dictionary<string, AuditEvent.WriterClaim> _claims = [];
        private readonly List<AuditVerdict.WriterLines> _lines = [];

        /// <summary>The counts so far, a copy the verdict keeps.</summary>
        public AuditVerdict.WriterLines[] Lines => [.. _lines];

        /// <summary>Counts one line; a writer's claim covers itself and its writer's lines after it.</summary>
        public void Count(AuditEvent record)
        {
            if (record is AuditEvent.WriterClaim claim) _claims[record.Writer] = claim;
            AuditEvent.WriterClaim? stated = _claims.GetValueOrDefault(record.Writer);

            int at = _lines.FindIndex(lines => lines.Writer == record.Writer && lines.Claim == stated);
            if (at < 0)
            {
                _lines.Add(new AuditVerdict.WriterLines(record.Writer, stated, 1));
                return;
            }

            _lines[at] = _lines[at] with { Lines = _lines[at].Lines + 1 };
        }
    }

    // The torn bytes as a line must name them, and where they are, for a reader.
    private static (TornBytes Bytes, TornTail Where) TearOf(string file, FileLine line) =>
        (TornBytes.Of(file, line.Offset, line.Bytes),
            new TornTail(file, line.Number, line.Offset, line.Bytes.Length));
}
