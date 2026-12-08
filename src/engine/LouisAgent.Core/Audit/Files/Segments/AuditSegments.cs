namespace LouisAgent.Core.Audit.Files.Segments;

/// <summary>
/// The audit record's files in a folder, each a segment of its month: which one a moment writes to, and which is the
/// newest, in the order the chain runs through them.
/// </summary>
public static class AuditSegments
{
    // Every segment's name fits it; a file that does but isn't a segment is passed over when its name is read.
    private const string Pattern = "audit-*.jsonl";

    /// <summary>The month's first file, by the UTC month of the moment, such as audit-2026-12.jsonl.</summary>
    public static string FileName(DateTimeOffset at) => AuditSegment.Of(at).FileName;

    /// <summary>The folder's segments, oldest first, in the order the chain runs through them.</summary>
    public static IEnumerable<string> All(string folder) =>
        Directory.EnumerateFiles(folder, Pattern)
            .Select(path => (Path: path, Segment: SegmentOf(path)))
            .Where(file => file.Segment is not null)
            .OrderBy(file => file.Segment)
            .Select(file => file.Path);

    /// <summary>The newest segment in the folder, or null when it holds none.</summary>
    public static string? Latest(string folder) => All(folder).LastOrDefault();

    /// <summary>
    /// The file a write at this moment goes to: the moment's month, or a newer segment already there, so a clock
    /// behind another writer's never writes into a segment the chain has left.
    /// </summary>
    public static string Target(string folder, string? latest, DateTimeOffset at)
    {
        AuditSegment month = AuditSegment.Of(at);
        AuditSegment? newest = latest is null ? null : SegmentOf(latest);
        return newest?.CompareTo(month) > 0 ? latest! : Path.Combine(folder, month.FileName);
    }

    /// <summary>
    /// The file a write goes to after torn bytes: the newest segment's next, or the moment's month when the newest's
    /// month has passed. Either is newer than every segment there, so none is ever written over.
    /// </summary>
    public static string AfterTear(string folder, string latest, DateTimeOffset at)
    {
        AuditSegment month = AuditSegment.Of(at);
        AuditSegment newest = SegmentOf(latest)!;
        AuditSegment next = newest.CompareTo(month) < 0 ? month : newest.Next;
        return Path.Combine(folder, next.FileName);
    }

    /// <summary>The segment a file's name says it is, or null when it is none.</summary>
    private static AuditSegment? SegmentOf(string path) =>
        AuditSegment.TryParse(Path.GetFileName(path), out AuditSegment? segment) ? segment : null;
}
