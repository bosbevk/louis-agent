namespace LouisAgent.Api.Sessions.Store.Setup;

/// <summary>
/// What a store needs made before its first call, such as its indexes: made once for everyone, and tried again by the
/// next caller when an attempt failed.
/// </summary>
/// <remarks>
/// Lazy Load (Fowler, PoEAA), with a failure let go: a <see cref="Lazy{T}"/> task keeps its first failure for as long
/// as the process runs, so a database away for a moment would stay away for the store until a restart.
/// </remarks>
/// <seealso href="https://martinfowler.com/eaaCatalog/lazyLoad.html">Martin Fowler: Lazy Load</seealso>
internal sealed class StoreSetup(Func<Task> make)
{
    private readonly Lock _gate = new();

    /// <summary>The attempt that is going, or the last one; none before the first call.</summary>
    private Task? _attempt;

    /// <summary>
    /// Waits until it is made, or fails as the attempt it waited for did. Giving up ends only this caller's wait.
    /// </summary>
    public Task EnsureDoneAsync(CancellationToken cancellationToken = default) =>
        TakeAttempt().WaitAsync(cancellationToken);

    /// <summary>The attempt everyone waits for: a new one only when there is none, or the last one failed.</summary>
    private Task TakeAttempt()
    {
        lock (_gate)
        {
            bool failed = _attempt is { IsCompleted: true, IsCompletedSuccessfully: false };
            // Started on the thread pool, so the lock is never held while the work itself runs.
            if (_attempt is null || failed) _attempt = Task.Run(make);
            return _attempt;
        }
    }
}
