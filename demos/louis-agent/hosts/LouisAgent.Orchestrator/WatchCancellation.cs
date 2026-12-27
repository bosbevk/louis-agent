namespace LouisAgent.Orchestrator;

/// <summary>Lets Ctrl+C stop the watch until the watch ends.</summary>
internal sealed class WatchCancellation : IAsyncDisposable
{
    /// <summary>Held while a key press and the end of the watch settle which came first.</summary>
    private readonly Lock _gate = new();

    /// <summary>Signals the work in progress to stop.</summary>
    private readonly CancellationTokenSource _source = new();

    /// <summary>The callbacks still running after Ctrl+C.</summary>
    private Task _callbacks = Task.CompletedTask;

    /// <summary>The watch has ended.</summary>
    private bool _hasEnded;

    /// <summary>Listens for Ctrl+C while the watch runs.</summary>
    public WatchCancellation() => Console.CancelKeyPress += OnCancelKeyPress;

    /// <summary>Tells the watch and its work when to stop.</summary>
    public CancellationToken Token => _source.Token;

    /// <summary>Stops the watch once, even if Ctrl+C is pressed again.</summary>
    private void OnCancelKeyPress(object? sender, ConsoleCancelEventArgs e)
    {
        e.Cancel = true;
        lock (_gate)
        {
            if (_hasEnded || _source.IsCancellationRequested) return;
            _callbacks = _source.CancelAsync();
        }
    }

    /// <summary>Closes the watch to any key press the console has already dispatched.</summary>
    private void End()
    {
        lock (_gate) _hasEnded = true;
    }

    /// <summary>Stops listening and lets the last cancellation finish.</summary>
    public async ValueTask DisposeAsync()
    {
        End();
        Console.CancelKeyPress -= OnCancelKeyPress;
        await _callbacks.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        _source.Dispose();
    }
}
