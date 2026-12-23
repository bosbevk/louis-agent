namespace LouisAgent.Cli.Replies;

/// <summary>
/// One reply while it runs, for whoever wants to stop it. A stop that comes once the reply has ended does nothing, and
/// says so.
/// </summary>
/// <param name="stopping">Stops the reply too: the host's own stop.</param>
internal sealed class RunningReply(CancellationToken stopping) : IAsyncDisposable
{
    /// <summary>Held while a stop and the end of the reply settle which of them came first.</summary>
    private readonly Lock _gate = new();

    /// <summary>What tells the reply's work to stop.</summary>
    private readonly CancellationTokenSource _source = CancellationTokenSource.CreateLinkedTokenSource(stopping);

    /// <summary>The telling itself, once the person has stopped the reply.</summary>
    private Task _telling = Task.CompletedTask;

    /// <summary>The reply has ended.</summary>
    private bool _hasEnded;

    /// <summary>Tells the reply's work that it was stopped.</summary>
    public CancellationToken Token => _source.Token;

    /// <summary>Stops the reply, unless it has ended.</summary>
    public bool TryStop()
    {
        lock (_gate)
        {
            if (_hasEnded) return false;
            // The token says stopped at once, and what listens to it runs on another thread, so none of it can wait
            // for this lock or keep the Ctrl+C handler. Asked again, .NET has nothing left to tell.
            if (!_source.IsCancellationRequested) _telling = _source.CancelAsync();
            return true;
        }
    }

    /// <summary>The reply has ended, so nothing can stop it any more.</summary>
    public void End()
    {
        lock (_gate) _hasEnded = true;
    }

    /// <summary>Ends the reply and lets it go.</summary>
    public async ValueTask DisposeAsync()
    {
        End();
        // Let go earlier, .NET would drop what it hadn't told yet. What breaks on being told is no fault of the chat's.
        await _telling.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        _source.Dispose();
    }
}
