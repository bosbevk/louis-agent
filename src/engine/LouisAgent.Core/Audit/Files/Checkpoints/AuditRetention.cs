using LouisAgent.Core.Audit.Files.Segments;
using LouisAgent.Core.Audit.Integrity;
using LouisAgent.Core.Audit.Platform;

namespace LouisAgent.Core.Audit.Files.Checkpoints;

/// <summary>Publishes the retained chain's starting point before retiring an old, settled prefix.</summary>
internal sealed record AuditRetention(string FirstSegment, long Sequence, string Hash)
{
    private const string FileName = "retention-anchor.json";

    /// <summary>The chain position immediately before the first retained line.</summary>
    public ChainTip Tip => new(Sequence, Hash);

    /// <summary>The ordered segments the retained chain starts with, and optionally its anchor.</summary>
    public static List<string> Segments(string folder) => Segments(folder, out _);

    /// <summary>Skips the retired prefix, even if a restart occurs before all its files have been removed.</summary>
    public static List<string> Segments(string folder, out AuditRetention? anchor)
    {
        anchor = ReadAnchor(folder);
        List<string> all = [.. AuditSegments.All(folder)];
        if (anchor is null) return all;
        string first = anchor.FirstSegment;
        int at = all.FindIndex(file => Path.GetFileName(file) == first);
        if (at < 0) throw new InvalidDataException("The first retained audit segment is missing.");
        return all.GetRange(at, all.Count - at);
    }

    /// <summary>Commits a whole-month cutoff when both its recovery position and chain boundary can be verified.</summary>
    public static void Apply(string folder, AuditResume? resume, DateTimeOffset now, int months, IFolderSync folders)
    {
        if (months <= 0) return;
        var retained = Segments(folder, out AuditRetention? anchor);
        if (anchor is not null) DeletePrefix(folder, anchor, folders);
        if (resume is null || retained.Count < 2 ||
            !AuditSegment.TryParse(resume.Segment, out AuditSegment? needed)) return;

        int earliestMonth = MonthOf(AuditSegment.Of(now)) - months + 1;
        int cutoff = Math.Min(earliestMonth, MonthOf(needed));
        int keep = retained.FindIndex(path => MonthOf(SegmentOf(path)) >= cutoff);
        if (keep <= 0) return;
        string old = retained[keep - 1];
        string first = retained[keep];
        if (!AuditTail.TryReadEnd(old, out AuditLine? previous, out TornBytes? torn) || previous is null ||
            torn is not null || !Follows(first, previous.Tip)) return;

        anchor = new AuditRetention(Path.GetFileName(first), previous.Tip.Sequence, previous.Tip.Hash);
        AuditMetadata.Write(folder, FileName, anchor, folders);
        DeletePrefix(folder, anchor, folders);
    }

    /// <summary>Reads and checks the persisted anchor before it is trusted for verification or deletion.</summary>
    private static AuditRetention? ReadAnchor(string folder)
    {
        var anchor = AuditMetadata.Read<AuditRetention>(folder, FileName, requiredWhenPresent: true);
        if (anchor is null) return null;
        if (anchor.FirstSegment is not { Length: > 0 } ||
            !AuditSegment.TryParse(anchor.FirstSegment, out _) || anchor.Sequence < 1 ||
            !ChainHash.IsHash(anchor.Hash))
            throw new InvalidDataException("The audit retention anchor is invalid.");
        return anchor;
    }

    /// <summary>Deletes only the prefix covered by an anchor that still joins the first retained record.</summary>
    private static void DeletePrefix(string folder, AuditRetention anchor, IFolderSync folders)
    {
        var prefix = AuditSegments.All(folder).TakeWhile(path => Path.GetFileName(path) != anchor.FirstSegment).ToList();
        if (prefix.Count == 0) return;
        if (!Follows(Path.Combine(folder, anchor.FirstSegment), anchor.Tip))
            throw new InvalidDataException("The retained audit record does not follow its anchor.");
        // Persist the existing marker again before deleting, even if the previous directory sync failed.
        folders.Sync(folder);
        foreach (string file in prefix) File.Delete(file);
        folders.Sync(folder);
    }

    /// <summary>Checks the sequence and predecessor of the first retained whole line.</summary>
    private static bool Follows(string file, ChainTip tip) =>
        AuditFileLines.Of(file).FirstOrDefault() is { Whole: true } line &&
        AuditEnvelope.TryRead(line.Bytes, out AuditLine? first, out _) &&
        first.Envelope.Sequence == tip.NextSequence && first.Envelope.Previous == tip.Hash &&
        first.Envelope.Torn.Count == 0;

    /// <summary>The segment encoded in a path returned by the segment listing.</summary>
    private static AuditSegment SegmentOf(string path)
    {
        _ = AuditSegment.TryParse(Path.GetFileName(path), out AuditSegment? segment);
        return segment!;
    }

    /// <summary>A month number that can be compared across years.</summary>
    private static int MonthOf(AuditSegment segment) => segment.Year * 12 + segment.Month;
}
