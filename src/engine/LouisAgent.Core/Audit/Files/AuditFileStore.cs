using LouisAgent.Abstractions.Messages;
using LouisAgent.Core.Audit.Files.Segments;
using LouisAgent.Core.Audit.Integrity;
using LouisAgent.Core.Audit.Messages;
using LouisAgent.Core.Audit.Messages.Holes;
using LouisAgent.Core.Audit.Platform;
using LouisAgent.Core.Audit.Records;
using LouisAgent.Core.Audit.Sinks;

namespace LouisAgent.Core.Audit.Files;

/// <summary>
/// The default store: one line per record in a monthly file, the chain running on from month to month. It is made
/// only once its folder's name is durable, and keeps one writer at a time across threads and processes.
/// </summary>
public sealed class AuditFileStore : IAuditStore
{
    private const string AppendLock = "append.lock";
    private const byte NewLine = (byte)'\n';

    private readonly IFileLock _locks;
    private readonly IFolderSync _folders;
    private readonly TimeProvider _clock;
    private readonly AuditGate _gate;
    private readonly WriterLock _writer;

    /// <summary>Holds its parts; the folder and its writer's lock file are already made and durable.</summary>
    private AuditFileStore(string folder, WriterLock writer, IFileLock locks, IFolderSync folders, TimeProvider clock)
    {
        Where = folder;
        _writer = writer;
        _locks = locks;
        _folders = folders;
        _clock = clock;
        _gate = AuditGate.For(folder);
    }

    /// <summary>The folder the monthly files are in.</summary>
    public string Where { get; }

    /// <inheritdoc />
    public string Writer => _writer.Id;

    /// <inheritdoc />
    public AuditGuarantee Guarantee { get; } = AuditGuarantee.ForThisMachine();

    /// <summary>
    /// Makes the folder if it's missing, each new one synced in its parent, takes this process's writer of it, and
    /// gives a ready store.
    /// </summary>
    public static AuditFileStore Create(string folder, IFileLock locks, IFolderSync folders, TimeProvider clock)
    {
        string full = AuditFolder.FullPath(folder);
        MakeDurably(full, folders);

        // The writer's lock file is a new name, synced before any line can name it.
        WriterLock writer = WriterLock.For(full, locks);
        folders.Sync(full);

        return new AuditFileStore(full, writer, locks, folders, clock);
    }

    /// <inheritdoc />
    public Task AppendAsync(Func<ChainTip, AuditLine> lineAfter, AuditDurability durability,
        CancellationToken cancellationToken) =>
        InTurnAsync(() => Append(lineAfter, durability), cancellationToken);

    /// <inheritdoc />
    public async Task<int> RecoverAsync(Func<AuditEvent, ChainTip, AuditLine> lineOf,
        CancellationToken cancellationToken)
    {
        int ended = 0;
        await InTurnAsync(() => ended = Recover(lineOf), cancellationToken);
        return ended;
    }

    // This process's writers one at a time first, then one process at a time.
    private async Task InTurnAsync(Action work, CancellationToken cancellationToken)
    {
        using IDisposable inside = await _gate.EnterAsync(cancellationToken);
        using IDisposable appending = await _locks.TakeAsync(Path.Combine(Where, AppendLock), cancellationToken);
        work();
    }

    // Every start a gone writer left is ended as unknown, each its own flushed line, in the order they were written.
    private int Recover(Func<AuditEvent, ChainTip, AuditLine> lineOf)
    {
        IReadOnlyList<AuditEvent> abandoned = AuditRecovery.Abandoned(Where, Writer, _locks);
        foreach (AuditEvent start in abandoned)
        {
            AuditEvent end = start.UnknownEnd(_clock.GetUtcNow());
            Append(tip => lineOf(end, tip), AuditDurability.Flushed);
        }

        return abandoned.Count;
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

    // The line goes on after the newest file's own last line, and a new file's name is synced in its folder once its
    // first line is in it.
    private void Append(Func<ChainTip, AuditLine> lineAfter, AuditDurability durability)
    {
        string? latest = AuditSegments.Latest(Where);
        string target = AuditSegments.Target(Where, latest, _clock.GetUtcNow());
        AuditLine line = lineAfter(EndOf(latest));
        bool isNew = target != latest;

        WriteLine(target, isNew, line, durability);
        if (isNew) _folders.Sync(Where);
    }

    // The chain's end as the newest file holds it; a file that doesn't end in a whole line stops the write.
    private static ChainTip EndOf(string? latest)
    {
        if (latest is null) return ChainTip.Start;
        if (AuditTail.TryReadLast(latest, out AuditLine? last)) return last.Tip;

        var notWhole = new LastLineNotWholeHoles(latest);
        throw new InvalidDataException(MessageText.Format(AuditErrorMessage.LastLineNotWhole, notWhole));
    }

    // One write of the whole line and its newline, through to the disk when asked, write-through where the OS has it.
    private static void WriteLine(string file, bool isNew, AuditLine line, AuditDurability durability)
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
        stream.Flush(flushToDisk: durability == AuditDurability.Flushed);
    }
}
