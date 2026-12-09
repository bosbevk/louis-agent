namespace LouisAgent.Api.Sessions.Opening;

/// <summary>Tracks bounded, caller-scoped creates and cancellations for the lifetime of one peer instance.</summary>
internal sealed class SessionCreateOperations<TResult>(TimeSpan remember, TimeProvider clock)
{
    private const int MostOperations = 4096;
    private readonly object _gate = new();
    private readonly Dictionary<(string Caller, Guid Id), Operation> _operations = [];

    /// <summary>Creates once and gives concurrent retries the same response for the same caller and request.</summary>
    public async Task<TResult> CreateAsync(string caller, Guid id, string request,
        Func<Task<TResult>> create, Func<TResult, string?> sessionOf, Func<string, Task> remove,
        Func<TResult> cancelled, Func<TResult> conflict, Func<TResult> full, CancellationToken waiting)
    {
        Operation operation;
        bool starts;
        lock (_gate)
        {
            var key = (caller, id);
            if (!TryGetOrAdd(key, request, out operation, out starts)) return full();
            if (operation.Cancelled) return cancelled();
            if (!string.Equals(operation.Request, request, StringComparison.Ordinal)) return conflict();
        }

        if (starts) _ = CompleteAsync(operation, create, sessionOf, remove, cancelled);
        return await operation.Reply.Task.WaitAsync(waiting);
    }

    /// <summary>Records cancellation before a create or removes its child if it has already been published.</summary>
    public async Task<bool> CancelAsync(string caller, Guid id, Func<string, Task> remove)
    {
        string? session;
        Operation operation;
        lock (_gate)
        {
            if (!TryGetOrAdd((caller, id), null, out operation, out bool added)) return false;
            operation.Cancelled = true;
            if (added) operation.Expires = clock.GetUtcNow() + remember;
            session = operation.Session;
        }

        if (session is not null)
        {
            await remove(session);
            lock (_gate) operation.Session = null;
        }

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
    private async Task CompleteAsync(Operation operation, Func<Task<TResult>> create, Func<TResult, string?> sessionOf,
        Func<string, Task> remove, Func<TResult> cancelled)
    {
        try
        {
            TResult result = await create();
            string? session = sessionOf(result);
            lock (_gate)
            {
                operation.Session = session;
                if (!operation.Cancelled)
                {
                    operation.Expires = clock.GetUtcNow() + remember;
                    operation.Reply.TrySetResult(result);
                    return;
                }
            }

            if (session is not null) await remove(session);
            lock (_gate) operation.Session = null;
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
            lock (_gate) operation.Expires = clock.GetUtcNow() + remember;
        }
    }

    /// <summary>A create's reply, child id and cancellation marker, guarded by the registry lock.</summary>
    private sealed class Operation(string? request)
    {
        public string? Request { get; } = request;
        public TaskCompletionSource<TResult> Reply { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public bool Cancelled { get; set; }
        public string? Session { get; set; }
        public DateTimeOffset Expires { get; set; } = DateTimeOffset.MaxValue;
    }
}
