using LouisAgent.Abstractions.Messages;
using LouisAgent.Core.Audit.Files.Checkpoints;
using LouisAgent.Core.Audit.Files.Segments;
using LouisAgent.Core.Audit.Integrity;
using LouisAgent.Core.Audit.Messages;
using LouisAgent.Core.Audit.Messages.Holes;
using LouisAgent.Core.Audit.Messages.Holes.Locks;
using LouisAgent.Core.Audit.Platform;
using LouisAgent.Core.Audit.Records;
using LouisAgent.Core.Audit.Sinks;
using LouisAgent.Core.Config.Choices;
using LouisAgent.Core.Config.Limits;

namespace LouisAgent.Core.Audit.Files;

/// <summary>
/// The default store: one line per record in a monthly file, the chain running on from month to month. It is made
/// only once its folder's name is durable, and keeps one writer at a time across threads and processes.
/// </summary>
public sealed class AuditFileStore : IAuditStore
{
    private const string AppendLock = "append.lock";
    private const byte NewLine = (byte)'\n';

    private readonly string _format;
    private readonly IFileLock _locks;
    private readonly IFolderSync _folders;
    private readonly TimeProvider _clock;
    private readonly AuditGate _gate;
    private readonly WriterLock _writer;
    private readonly HostLimits _limits;
    private readonly string? _fileSystem;

    /// <summary>Holds its parts; the format's folder and its writer's lock file are already made and durable.</summary>
    private AuditFileStore(string audit, string format, WriterLock writer, IFileLock locks, IFolderSync folders,
        TimeProvider clock, HostLimits limits)
    {
        Where = audit;
        _format = format;
        _writer = writer;
        _locks = locks;
        _folders = folders;
        _clock = clock;
        _limits = limits;
        _gate = AuditGate.For(format);
        _fileSystem = AuditGuarantee.FileSystemOf(format);
        Guarantee = AuditGuarantee.For(OperatingSystem.IsLinux(), _fileSystem);
    }

    /// <summary>The audit folder it was given; the monthly files are in its format's folder inside it.</summary>
    public string Where { get; }

    /// <inheritdoc />
    public string Writer => _writer.Id;

    /// <inheritdoc />
    public AuditGuarantee Guarantee { get; }

    /// <summary>
    /// Makes the audit folder and its format's folder if they're missing, each new one synced in its parent, takes
    /// this process's writer of it, and gives a ready store; the host's limits say how long a write may wait for
    /// another writer. A folder that is a link, or lies under one, and a segment that is a link are refused first.
    /// </summary>
    public static AuditFileStore Create(string folder, IFileLock locks, IFolderSync folders, TimeProvider clock,
        HostLimits limits)
    {
        string audit = AuditFolder.FullPath(folder);
        string format = AuditFormat.FolderIn(audit);
        AuditFolder.RefuseLinks(format);
        MakeDurably(format, folders);

        // Reading the segments refuses one that is a link before the store is made beside it.
        _ = AuditSegments.Latest(format);

        // The writer's lock file is a new name, synced before any line can name it.
        WriterLock writer = WriterLock.For(format, locks);
        folders.Sync(format);

        return new AuditFileStore(audit, format, writer, locks, folders, clock, limits);
    }

    /// <inheritdoc />
    public Task AppendAsync(Func<ChainTip, AuditLine> lineAfter, CancellationToken cancellationToken) =>
        InTurnAsync(() => Append(lineAfter), cancellationToken);

    /// <inheritdoc />
    public async Task<int> OpenAsync(Func<AuditEvent, ChainTip, AuditLine> lineOf,
        CancellationToken cancellationToken)
    {
        int ended = 0;
        await InTurnAsync(() => ended = Open(lineOf), cancellationToken);
        return ended;
    }

    // This process's writers one at a time first, then one process at a time. Only the wait for the turn is bounded:
    // a writer that keeps it past the limit refuses this one, never hangs it, and work begun runs to its end.
    private async Task InTurnAsync(Action work, CancellationToken cancellationToken)
    {
        using var limit = new CancellationTokenSource(_limits.AuditLockTimeout, _clock);
        using var waiting = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, limit.Token);
        try
        {
            using IDisposable inside = await _gate.EnterAsync(waiting.Token);
            using IDisposable appending = await _locks.TakeAsync(Path.Combine(_format, AppendLock), waiting.Token);
            work();
        }
        catch (OperationCanceledException) when (limit.IsCancellationRequested &&
                                                 !cancellationToken.IsCancellationRequested)
        {
            var timedOut = new AuditLockTimedOutHoles(Where, Path.Combine(_format, AppendLock),
                _limits.AuditLockTimeout);
            throw new AuditUnavailableException(MessageText.Format(AuditErrorMessage.AuditLockTimedOut, timedOut));
        }
    }

    // The strict scan first, so a folder it refuses is left as it was; then this writer's claim, once per folder in
    // this process; then every start a gone writer left, ended as unknown, each its own flushed line, in order; and
    // only then the gone writers' lock files, once nothing of theirs is open.
    private int Open(Func<AuditEvent, ChainTip, AuditLine> lineOf)
    {
        IReadOnlyList<AuditEvent.ToolCall> abandoned =
            AuditRecovery.Abandoned(_format, Writer, _locks, out IReadOnlyList<string> settled, out AuditCheckpoint next);

        if (!_writer.Claimed)
        {
            var claim = AuditEvent.WriterClaim.Of(_clock.GetUtcNow(), ThisOs(), AuditStoreKind.File, _fileSystem,
                Guarantee);
            Append(tip => lineOf(claim, tip));
            _writer.Claimed = true;
        }

        foreach (AuditEvent.ToolCall start in abandoned)
        {
            AuditEvent.ToolCall end = start.UnknownEnd(_clock.GetUtcNow());
            Append(tip => lineOf(end, tip));
        }

        AuditRecovery.ClearLockFiles(_format, settled, _locks);
        if (next.Resume is not null)
        {
            next = next with { Writers = AuditRecovery.RemainingWriters(_format, next.Writers) };
            AuditMetadata.Write(_format, AuditCheckpoint.FileName, next, _folders);
        }
        if (Guarantee is { ReachesPersistentMedia: true, NewNamesDurable: true })
            AuditRetention.Apply(_format, next.Resume, _clock.GetUtcNow(), _limits.AuditRetentionMonths, _folders);
        return abandoned.Count;
    }

    // The family of system this process runs on, as its claim names it.
    private static OsFamily ThisOs()
    {
        if (OperatingSystem.IsLinux()) return OsFamily.Linux;
        if (OperatingSystem.IsWindows()) return OsFamily.Windows;
        if (OperatingSystem.IsMacOS()) return OsFamily.Mac;
        return OsFamily.Other;
    }

    // Each folder made here is synced in its parent, outermost first, so every name on the way is durable.
    private static void MakeDurably(string folder, IFolderSync folders)
    {
        Stack<string> missing = new();
        for (string? at = folder; at is not null && !Directory.Exists(at); at = Path.GetDirectoryName(at))
            missing.Push(at);

        Directory.CreateDirectory(folder);
        foreach (string made in missing) folders.Sync(Path.GetDirectoryName(made)!);
    }

    // The line goes on after the chain's end; after torn bytes it opens the next segment, which is never one already
    // there. A new file's name is synced in its folder once its first line is in it.
    private void Append(Func<ChainTip, AuditLine> lineAfter)
    {
        string? latest = AuditSegments.Latest(_format);
        ChainTip end = EndOf(_format);
        DateTimeOffset now = _clock.GetUtcNow();
        string target = end.Torn.Count == 0
            ? AuditSegments.Target(_format, latest, now)
            : AuditSegments.AfterTear(_format, latest!, now);
        AuditLine line = lineAfter(end);
        bool isNew = target != latest;

        WriteLine(target, isNew, line);
        if (isNew) _folders.Sync(_format);
    }

    // The newest whole line, and the torn bytes after it from every segment since, oldest first. A whole last line
    // that doesn't read stops the write, since it was changed, not torn.
    private static ChainTip EndOf(string folder)
    {
        List<TornBytes> torn = [];
        foreach (string segment in AuditSegments.All(folder).Reverse())
        {
            if (!AuditTail.TryReadEnd(segment, out AuditLine? last, out TornBytes? tear)) throw NotWhole(segment);
            if (tear is not null) torn.Insert(0, tear);
            if (last is not null) return last.Tip with { Torn = torn };
        }

        return ChainTip.Start with { Torn = torn };
    }

    // The refusal that names the segment whose whole last line doesn't read.
    private static InvalidDataException NotWhole(string segment)
    {
        var notWhole = new LastLineNotWholeHoles(segment);
        return new InvalidDataException(MessageText.Format(AuditErrorMessage.LastLineNotWhole, notWhole));
    }

    // One write of the whole line and its newline, flushed through to the disk, write-through where the OS has it.
    private static void WriteLine(string file, bool isNew, AuditLine line)
    {
        var options = new FileStreamOptions
        {
            Mode = isNew ? FileMode.CreateNew : FileMode.Append,
            Access = FileAccess.Write,
            Share = FileShare.ReadWrite | FileShare.Delete,
            Options = FileOptions.WriteThrough,
        };
        byte[] whole = [.. line.Bytes, NewLine];

        using var stream = new FileStream(file, options);
        stream.Write(whole);
        stream.Flush(flushToDisk: true);
    }
}
