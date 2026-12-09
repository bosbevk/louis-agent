using LouisAgent.Abstractions.Messages;
using LouisAgent.Core.Audit.Files.Checkpoints;
using LouisAgent.Core.Audit.Files.Segments;
using LouisAgent.Core.Audit.Integrity;
using LouisAgent.Core.Audit.Integrity.Reading;
using LouisAgent.Core.Audit.Messages;
using LouisAgent.Core.Audit.Messages.Holes;
using LouisAgent.Core.Audit.Messages.Holes.Records;
using LouisAgent.Core.Audit.Platform;
using LouisAgent.Core.Audit.Records;
using LouisAgent.Core.Audit.Sinks;

namespace LouisAgent.Core.Audit.Files;

/// <summary>
/// Finds the effects' starts with no end that a gone writer left in a folder, and clears away a gone writer's lock file
/// once nothing of its is open. A writer is gone when its lock file can be taken; one whose lock file can't be looked
/// at stops recovery, since a guess could end a call still running.
/// </summary>
internal static class AuditRecovery
{
    /// <summary>
    /// The open starts of every other writer whose process is gone, in the order they were written, and the writers
    /// that will have nothing open once those are ended: every other writer a line names, but those still running.
    /// </summary>
    public static IReadOnlyList<AuditEvent.ToolCall> Abandoned(string folder, string self, IFileLock locks,
        out IReadOnlyList<string> settled, out AuditCheckpoint next)
    {
        var open = OpenStarts(folder, out HashSet<string> named, out AuditResume? last);
        List<AuditEvent.ToolCall> others = [.. open.Values.Select(value => value.Start).Where(start => start.Writer != self)];

        // Each writer is asked once, and all before anything is written, so a failure leaves the folder as it was.
        Dictionary<string, bool> gone = [];
        foreach (AuditEvent.ToolCall start in others) gone.TryAdd(start.Writer, IsGone(folder, start, locks));

        var running = others.Where(start => !gone[start.Writer]).Select(start => start.Writer).ToHashSet();
        settled = [.. named.Where(writer => writer != self && !running.Contains(writer))];
        AuditResume? oldest = open.Values.FirstOrDefault(value =>
            value.Start.Writer == self || running.Contains(value.Start.Writer)).Position;
        next = new AuditCheckpoint(oldest ?? last, [.. named]);
        return [.. others.Where(start => gone[start.Writer])];
    }

    /// <summary>
    /// Clears away the lock files of writers with nothing open whose process is gone, each deleted while its lock is
    /// held, so a writer starting up can never lose its file.
    /// </summary>
    public static void ClearLockFiles(string folder, IReadOnlyList<string> settled, IFileLock locks)
    {
        foreach (string writer in settled)
        {
            if (LockFileIn(folder, writer) is not { } lockFile || !File.Exists(lockFile)) continue;
            try
            {
                using IDisposable? taken = locks.TryTakeExisting(lockFile);
                if (taken is not null) File.Delete(lockFile);
            }
            catch (Exception failure) when (failure is IOException or UnauthorizedAccessException)
            {
                // A file that can't be taken or deleted now is left for the next start: clearing up never stops one.
            }
        }
    }

    /// <summary>Keeps only the recorded writer ids whose lock files still exist.</summary>
    public static string[] RemainingWriters(string folder, IEnumerable<string> writers) =>
        [.. writers.Where(writer => LockFileIn(folder, writer) is { } file && File.Exists(file))];

    /// <summary>Reads from the checked cursor while retaining each start until its matching end.</summary>
    private static OrderedDictionary<string, (AuditEvent.ToolCall Start, AuditResume Position)> OpenStarts(
        string folder, out HashSet<string> named, out AuditResume? last)
    {
        named = new HashSet<string>(StringComparer.Ordinal);
        last = null;
        OrderedDictionary<string, (AuditEvent.ToolCall Start, AuditResume Position)> open = [];
        var segments = AuditRetention.Segments(folder);
        var checkpoint = AuditMetadata.Read<AuditCheckpoint>(folder, AuditCheckpoint.FileName, requiredWhenPresent: false);
        long? offset = checkpoint?.Resume?.Resolve(segments);
        IEnumerable<string> toRead = segments;
        if (checkpoint?.Resume is { } resume && offset is not null)
        {
            toRead = segments.SkipWhile(path => Path.GetFileName(path) != resume.Segment);
            if (checkpoint.Writers is not null) named.UnionWith(checkpoint.Writers);
            last = resume.After ? resume : null;
        }

        foreach (string segment in toRead)
        {
            foreach (var (record, position) in Records(segment, offset ?? 0))
            {
                last = position with { After = true };
                named.Add(record.Writer);
                if (record is not AuditEvent.ToolCall call) continue;
                if (call.Stage == AuditStage.Started) open.TryAdd(call.Operation, (call, position));
                else open.Remove(call.Operation);
            }
            offset = null;
        }

        return open;
    }

    // The records of one file's whole lines whose envelope reads, streamed. A torn tail and a bad envelope are the
    // verifier's to name, but a record inside a good envelope that doesn't read stops recovery, since what it hides
    // could be a call still running.
    private static IEnumerable<(AuditEvent Record, AuditResume Position)> Records(string file, long offset)
    {
        foreach (FileLine line in AuditFileLines.From(file, offset))
        {
            if (!line.Whole || !AuditEnvelope.TryRead(line.Bytes, out AuditLine? read, out _)) continue;
            var position = new AuditResume(Path.GetFileName(file), line.Offset, read.Envelope.Sequence,
                read.Tip.Hash, After: false);
            yield return (RecordOf(file, read), position);
        }
    }

    // The line's record, or the refusal that names where it is and why it doesn't read.
    private static AuditEvent RecordOf(string file, AuditLine line)
    {
        if (AuditEventReader.TryRead(line.RecordBytes, out AuditEvent? record, out string? reason)) return record;

        var unreadable = new RecordUnreadableHoles(file, line.Envelope.Sequence, reason);
        throw new AuditUnavailableException(MessageText.Format(AuditErrorMessage.RecordUnreadable, unreadable));
    }

    // A lock file taken at once belongs to a process that is gone, and one held to a live one. A lock file that isn't
    // in the folder, isn't there or can't be opened is never guessed at.
    private static bool IsGone(string folder, AuditEvent.ToolCall start, IFileLock locks)
    {
        if (LockFileIn(folder, start.Writer) is not { } lockFile)
            throw NotInspectable(start, Path.GetFullPath(Path.Combine(folder, WriterLock.FileName(start.Writer))));

        try
        {
            using IDisposable? taken = locks.TryTakeExisting(lockFile);
            return taken is not null;
        }
        catch (Exception failure) when (failure is IOException or UnauthorizedAccessException)
        {
            throw NotInspectable(start, lockFile, failure);
        }
    }

    // A writer's lock file, or none when the id a line gives would put it outside the folder or under another name,
    // as one that walks out of its file name with a separator would.
    private static string? LockFileIn(string folder, string writer)
    {
        string name = WriterLock.FileName(writer);
        string lockFile = Path.GetFullPath(Path.Combine(folder, name));
        bool inFolder = AuditFolder.Comparer.Equals(Path.GetDirectoryName(lockFile), folder);
        return inFolder && Path.GetFileName(lockFile) == name ? lockFile : null;
    }

    // The refusal that names the start and the lock file that couldn't be looked at.
    private static AuditUnavailableException NotInspectable(AuditEvent.ToolCall start, string lockFile,
        Exception? failure = null)
    {
        var notInspectable = new WriterNotInspectableHoles(start.Operation, lockFile);
        return new AuditUnavailableException(
            MessageText.Format(AuditErrorMessage.WriterNotInspectable, notInspectable), failure);
    }
}
