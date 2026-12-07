using System.Collections.Concurrent;

namespace LouisAgent.Core.Audit.Files;

/// <summary>
/// One writer at a time for an audit folder, inside this process. Every sink on the same folder gets the same gate,
/// since an OS file lock is a process's and doesn't keep two of its threads apart.
/// </summary>
public sealed class AuditGate
{
    // Windows names a path in any case; Linux tells two cases apart.
    private static readonly ConcurrentDictionary<string, AuditGate> Gates = new(
        OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);

    private readonly SemaphoreSlim _one = new(1, 1);

    /// <summary>The folder's gate, the same one however its path is spelled.</summary>
    public static AuditGate For(string folder) =>
        Gates.GetOrAdd(Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder)), _ => new AuditGate());

    /// <summary>Waits for the gate, and holds it until what it gives back is disposed.</summary>
    public async Task<IDisposable> EnterAsync(CancellationToken cancellationToken)
    {
        await _one.WaitAsync(cancellationToken);
        return new Entered(_one);
    }

    /// <summary>A writer inside the gate, who lets the next in once, however often it is disposed.</summary>
    private sealed class Entered(SemaphoreSlim one) : IDisposable
    {
        private int _left;

        /// <summary>Lets the next writer in, the first time only.</summary>
        public void Dispose()
        {
            if (Interlocked.Exchange(ref _left, 1) == 0) one.Release();
        }
    }
}
