namespace LouisAgent.Core.Audit.Platform;

/// <summary>
/// A lock on a file that other processes respect, let go when it is disposed or its process dies. It is held by a
/// process, so two threads of one process aren't kept apart by it on every OS.
/// </summary>
public interface IFileLock
{
    /// <summary>Takes the lock at once, or gives null when another process holds it.</summary>
    IDisposable? TryTake(string path);

    /// <summary>
    /// Takes the lock on a file that must already be there, or gives null when another process holds it; a missing
    /// file is refused, never made.
    /// </summary>
    IDisposable? TryTakeExisting(string path);

    /// <summary>Waits until the lock is free, and takes it.</summary>
    Task<IDisposable> TakeAsync(string path, CancellationToken cancellationToken);
}
