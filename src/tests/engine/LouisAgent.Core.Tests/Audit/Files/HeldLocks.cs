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

    /// <summary>
    /// The names of the lock files that answer their first look and then fail as a file the OS won't open would.
    /// </summary>
    public HashSet<string> FailingAfterFirstLook { get; } = [];

    /// <summary>Every lock file looked at for whether its writer lives, in order.</summary>
    public List<string> Probed { get; } = [];

    /// <inheritdoc />
    public IDisposable? TryTake(string path) => _os.TryTake(path);

    /// <inheritdoc />
    public IDisposable? TryTakeExisting(string path)
    {
        string name = Path.GetFileName(path);
        bool lookedAtBefore = Probed.Contains(path);
        Probed.Add(path);
        if (lookedAtBefore && FailingAfterFirstLook.Contains(name))
            throw new IOException($"The process cannot access the file '{path}'.");
        return HeldElsewhere.Contains(name) ? null : _os.TryTakeExisting(path);
    }

    /// <summary>Waits, as the OS's lock does, until a lock held elsewhere is let go or the wait is cancelled.</summary>
    public async Task<IDisposable> TakeAsync(string path, CancellationToken cancellationToken)
    {
        while (HeldElsewhere.Contains(Path.GetFileName(path)))
            await Task.Delay(TimeSpan.FromMilliseconds(10), cancellationToken);
        return await _os.TakeAsync(path, cancellationToken);
    }
}
