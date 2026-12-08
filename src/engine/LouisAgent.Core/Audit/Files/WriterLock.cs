using System.Collections.Concurrent;
using LouisAgent.Core.Audit.Platform;

namespace LouisAgent.Core.Audit.Files;

/// <summary>
/// This process as the one writer of an audit folder: the id its lines name, and its lock file, held until the
/// process ends so that another process's recovery can tell it is alive.
/// </summary>
/// <remarks>
/// Multiton, keyed by the folder: one instance per folder in a process, never one per sink. A Linux lock belongs to
/// the process, so two sinks of one process can't tell each other apart by their locks, and closing any handle to
/// the file would let the lock go; a second instance for the same folder would be both.
/// </remarks>
public sealed class WriterLock
{
    private static readonly ConcurrentDictionary<string, Lazy<WriterLock>> Writers = new(AuditFolder.Comparer);

    // Kept for the life of the process: let go or collected, the lock would go with it.
    private readonly IDisposable _held;

    private WriterLock(string id, IDisposable held)
    {
        Id = id;
        _held = held;
    }

    /// <summary>The id every line this process writes to the folder names.</summary>
    public string Id { get; }

    /// <summary>
    /// Whether this writer's claim is on the disk in its folder, so every store of the folder in this process states
    /// it once between them; set only once the line is flushed.
    /// </summary>
    internal bool Claimed { get; set; }

    /// <summary>The folder's writer in this process, its lock taken the first time it is asked for.</summary>
    public static WriterLock For(string folder, IFileLock locks)
    {
        string full = AuditFolder.FullPath(folder);
        return Writers.GetOrAdd(full, _ => new Lazy<WriterLock>(() => Take(full, locks))).Value;
    }

    /// <summary>The name of a writer's lock file in its folder.</summary>
    public static string FileName(string id) => $"writer-{id}.lock";

    // A new id each time, so its lock file is new and nothing else can hold it.
    private static WriterLock Take(string folder, IFileLock locks)
    {
        while (true)
        {
            string id = Guid.NewGuid().ToString("N");
            if (locks.TryTake(Path.Combine(folder, FileName(id))) is { } held) return new WriterLock(id, held);
        }
    }
}
