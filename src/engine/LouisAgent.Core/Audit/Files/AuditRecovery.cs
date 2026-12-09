using LouisAgent.Abstractions.Messages;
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
        out IReadOnlyList<string> settled)
    {
        IEnumerable<AuditEvent.ToolCall> open = OpenStarts(folder, out HashSet<string> named);
        List<AuditEvent.ToolCall> others = [.. open.Where(start => start.Writer != self)];

        // Each writer is asked once, and all before anything is written, so a failure leaves the folder as it was.
        Dictionary<string, bool> gone = [];
        foreach (AuditEvent.ToolCall start in others) gone.TryAdd(start.Writer, IsGone(folder, start, locks));

        var running = others.Where(start => !gone[start.Writer]).Select(start => start.Writer).ToHashSet();
        settled = [.. named.Where(writer => writer != self && !running.Contains(writer))];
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

    // Every file is read, oldest first, keeping each start until its end turns up, and every writer a line names; a
    // line that doesn't read is the verifier's to name, and is passed over here.
    private static IEnumerable<AuditEvent.ToolCall> OpenStarts(string folder, out HashSet<string> named)
    {
        named = new HashSet<string>(StringComparer.Ordinal);
        OrderedDictionary<string, AuditEvent.ToolCall> open = [];
        foreach (AuditEvent record in AuditSegments.All(folder).SelectMany(Records))
        {
            named.Add(record.Writer);
            if (record is not AuditEvent.ToolCall call) continue;
            if (call.Stage == AuditStage.Started) open.TryAdd(call.Operation, call);
            else open.Remove(call.Operation);
        }

        return open.Values;
    }

    // The records of one file's whole lines whose envelope reads, streamed. A torn tail and a bad envelope are the
    // verifier's to name, but a record inside a good envelope that doesn't read stops recovery, since what it hides
    // could be a call still running.
    private static IEnumerable<AuditEvent> Records(string file) =>
        AuditFileLines.Of(file)
            .Select(line => line.Whole && AuditEnvelope.TryRead(line.Bytes, out AuditLine? read, out _) ? read : null)
            .OfType<AuditLine>()
            .Select(read => RecordOf(file, read));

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
