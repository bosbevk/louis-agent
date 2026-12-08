using LouisAgent.Core.Audit.Platform;

namespace LouisAgent.Core.Tests.Audit.Files;

/// <summary>
/// The OS's own lock, except that the lock files the test names are held by another process, as a live writer's
/// would be; every look at a lock file that must already be there is recorded.
/// </summary>
internal sealed class HeldLocks : IFileLock
{
    private readonly OsFileLock _os = new();

    /// <summary>The names of the lock files another process holds.</summary>
    public HashSet<string> HeldElsewhere { get; } = [];

    /// <summary>Every lock file looked at for whether its writer lives, in order.</summary>
    public List<string> Probed { get; } = [];

    /// <inheritdoc />
    public IDisposable? TryTake(string path) => _os.TryTake(path);

    /// <inheritdoc />
    public IDisposable? TryTakeExisting(string path)
    {
        Probed.Add(path);
        return HeldElsewhere.Contains(Path.GetFileName(path)) ? null : _os.TryTakeExisting(path);
    }

    /// <summary>Waits, as the OS's lock does, until a lock held elsewhere is let go or the wait is cancelled.</summary>
    public async Task<IDisposable> TakeAsync(string path, CancellationToken cancellationToken)
    {
        while (HeldElsewhere.Contains(Path.GetFileName(path)))
            await Task.Delay(TimeSpan.FromMilliseconds(10), cancellationToken);
        return await _os.TakeAsync(path, cancellationToken);
    }
}
