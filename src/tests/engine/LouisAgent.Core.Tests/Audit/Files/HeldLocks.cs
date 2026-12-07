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

    /// <inheritdoc />
    public Task<IDisposable> TakeAsync(string path, CancellationToken cancellationToken) =>
        _os.TakeAsync(path, cancellationToken);
}
