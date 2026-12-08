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
/// Finds the effects' starts with no end that a gone writer left in a folder. A writer is gone when its lock file can
/// be taken; one whose lock file can't be looked at stops recovery, since a guess could end a call still running.
/// </summary>
internal static class AuditRecovery
{
    /// <summary>The open starts of every other writer whose process is gone, in the order they were written.</summary>
    public static IReadOnlyList<AuditEvent.ToolCall> Abandoned(string folder, string self, IFileLock locks)
    {
        List<AuditEvent.ToolCall> others = [.. OpenStarts(folder).Where(start => start.Writer != self)];

        // Each writer is asked once, and all before anything is written, so a failure leaves the folder as it was.
        Dictionary<string, bool> gone = [];
        foreach (AuditEvent.ToolCall start in others) gone.TryAdd(start.Writer, IsGone(folder, start, locks));

        return [.. others.Where(start => gone[start.Writer])];
    }

    // Every file is read, oldest first, keeping each start until its end turns up; a line that doesn't read is the
    // verifier's to name, and is passed over here.
    private static IEnumerable<AuditEvent.ToolCall> OpenStarts(string folder)
    {
        OrderedDictionary<string, AuditEvent.ToolCall> open = [];
        foreach (AuditEvent.ToolCall record in AuditSegments.All(folder).SelectMany(Calls))
        {
            if (record.Stage == AuditStage.Started) open.TryAdd(record.Operation, record);
            else open.Remove(record.Operation);
        }

        return open.Values;
    }

    // The tool calls of one file's whole lines whose envelope reads, streamed; a line of another kind pairs nothing.
    // A torn tail and a bad envelope are the verifier's to name, but a record inside a good envelope that doesn't read
    // stops recovery, since what it hides could be a call still running.
    private static IEnumerable<AuditEvent.ToolCall> Calls(string file) =>
        AuditFileLines.Of(file)
            .Select(line => line.Whole && AuditEnvelope.TryRead(line.Bytes, out AuditLine? read, out _) ? read : null)
            .OfType<AuditLine>()
            .Select(read => RecordOf(file, read))
            .OfType<AuditEvent.ToolCall>();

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
        string lockFile = Path.GetFullPath(Path.Combine(folder, WriterLock.FileName(start.Writer)));
        if (!AuditFolder.Comparer.Equals(Path.GetDirectoryName(lockFile), folder))
            throw NotInspectable(start, lockFile);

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

    // The refusal that names the start and the lock file that couldn't be looked at.
    private static AuditUnavailableException NotInspectable(AuditEvent.ToolCall start, string lockFile,
        Exception? failure = null)
    {
        var notInspectable = new WriterNotInspectableHoles(start.Operation, lockFile);
        return new AuditUnavailableException(
            MessageText.Format(AuditErrorMessage.WriterNotInspectable, notInspectable), failure);
    }
}
