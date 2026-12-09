namespace LouisAgent.Api.Sessions.Opening;

/// <summary>Tracks bounded, caller-scoped creates and cancellations for the lifetime of one peer instance.</summary>
internal sealed class SessionCreateOperations<TResult>(TimeSpan remember, TimeProvider clock, Action? cleanupFailed = null)
{
    private const int MostOperations = 4096;
    internal static readonly TimeSpan CreateWithin = TimeSpan.FromSeconds(30);
    private readonly object _gate = new();
    private readonly Dictionary<(string Caller, Guid Id), Operation> _operations = [];

    /// <summary>Creates once and gives concurrent retries the same response for the same caller and request.</summary>
    public async Task<TResult> CreateAsync(string caller, Guid id, string request,
        Func<CancellationToken, Task<TResult>> create, Func<TResult, string?> sessionOf, Func<string, Task> remove,
        Func<TResult> cancelled, Func<TResult> conflict, Func<TResult> full, CancellationToken waiting)
    {
        var (operation, starts, refusal) = Locked(() =>
        {
            var key = (caller, id);
            if (!TryGetOrAdd(key, request, out Operation entry, out bool added)) return (entry, added, full);
            if (entry.Cancelled) return (entry, added, cancelled);
            if (!string.Equals(entry.Request, request, StringComparison.Ordinal)) return (entry, added, conflict);
            return (entry, added, (Func<TResult>?)null);
        });

        if (refusal is not null) return refusal();
        if (starts) _ = CompleteAsync(operation, create, sessionOf, remove, cancelled);
        return await operation.Reply.Task.WaitAsync(waiting);
    }

    /// <summary>Accepts cancellation. Another request may already be removing the child.</summary>
    public async Task<bool> CancelAsync(string caller, Guid id, Func<string, Task> remove)
    {
        var operation = Locked(() =>
        {
            if (!TryGetOrAdd((caller, id), null, out Operation entry, out bool added))
                return (Operation?)null;
            entry.Cancelled = true;
            if (added) entry.Expires = clock.GetUtcNow() + remember;
            return entry;
        });

        if (operation is null) return false;
        await CleanAsync(operation, remove);

        return true;
    }

    /// <summary>Starts a new entry if there is room, dropping only expired operations.</summary>
    private bool TryGetOrAdd((string Caller, Guid Id) key, string? request, out Operation operation, out bool added)
    {
        var now = clock.GetUtcNow();
        if (_operations.TryGetValue(key, out operation!) && operation.Expires > now)
        {
            added = false;
            return true;
        }

        _operations.Remove(key);
        if (_operations.Count >= MostOperations)
        {
            foreach (var expired in _operations.Where(pair => pair.Value.Expires <= now).Select(pair => pair.Key).ToArray())
                _operations.Remove(expired);
        }

        added = _operations.Count < MostOperations;
        if (!added) return false;
        operation = new Operation(request);
        _operations.Add(key, operation);
        return true;
    }

    /// <summary>Publishes the result or deletes the child if cancellation won the race.</summary>
    private async Task CompleteAsync(Operation operation, Func<CancellationToken, Task<TResult>> create, Func<TResult, string?> sessionOf,
        Func<string, Task> remove, Func<TResult> cancelled)
    {
        using var deadline = new CancellationTokenSource(CreateWithin, clock);
        using var expired = deadline.Token.Register(() => MarkExpired(operation, cancelled));
        try
        {
            TResult result = await create(deadline.Token);
            string? session = sessionOf(result);
            bool published = Locked(() =>
            {
                operation.Session = session;
                if (operation.Cancelled || deadline.IsCancellationRequested) return false;
                operation.Expires = clock.GetUtcNow() + remember;
                return operation.Reply.TrySetResult(result);
            });
            if (published) return;

            try
            {
                await CleanAsync(operation, remove);
            }
            catch (Exception)
            {
                // The removal path already reported the failure and retained the child for retry.
            }
            operation.Reply.TrySetResult(cancelled());
        }
        catch (OperationCanceledException) when (deadline.IsCancellationRequested)
        {
            operation.Reply.TrySetResult(cancelled());
        }
        catch (Exception error)
        {
            operation.Reply.TrySetException(error);
            // A disconnected request may be the only waiter.
            _ = operation.Reply.Task.Exception;
        }
        finally
        {
            Locked(() => operation.Expires = clock.GetUtcNow() + remember);
        }
    }

    /// <summary>A timed-out create is cancelled and its key remains reserved for the normal retry window.</summary>
    private void MarkExpired(Operation operation, Func<TResult> cancelled)
    {
        lock (_gate)
        {
            if (operation.Reply.Task.IsCompleted) return;
            operation.Cancelled = true;
            operation.Expires = clock.GetUtcNow() + remember;
            operation.Reply.TrySetResult(cancelled());
        }
    }

    /// <summary>Claims the child for one remover at a time and leaves failed cleanup available for retry.</summary>
    private async Task CleanAsync(Operation operation, Func<string, Task> remove)
    {
        string? session = Locked(() =>
        {
            if (operation.Cleaning || operation.Session is null) return null;
            operation.Cleaning = true;
            return operation.Session;
        });
        if (session is null) return;

        bool removed = false;
        try
        {
            await remove(session);
            removed = true;
        }
        catch (Exception)
        {
            cleanupFailed?.Invoke();
            throw;
        }
        finally
        {
            Locked(() =>
            {
                if (removed) operation.Session = null;
                operation.Cleaning = false;
                return removed;
            });
        }
    }

    /// <summary>Changes registry state synchronously without holding the lock across network or store work.</summary>
    private T Locked<T>(Func<T> action)
    {
        lock (_gate) return action();
    }

    /// <summary>A create's reply, child id and cancellation marker, guarded by the registry lock.</summary>
    private sealed class Operation(string? request)
    {
        public string? Request { get; } = request;
        public TaskCompletionSource<TResult> Reply { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public bool Cancelled { get; set; }
        public bool Cleaning { get; set; }
        public string? Session { get; set; }
        public DateTimeOffset Expires { get; set; } = DateTimeOffset.MaxValue;
    }
}
