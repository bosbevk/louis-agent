using LouisAgent.Abstractions.Messages;
using LouisAgent.Core.Audit.Messages;
using LouisAgent.Core.Audit.Messages.Holes;

namespace LouisAgent.Core.Audit.Platform;

/// <summary>
/// The OS's own lock on the file's first byte, which it lets go when the holder's process dies: an advisory
/// <c>fcntl</c> lock on Linux, a byte-range lock on Windows. macOS has none in .NET, so taking one there is refused.
/// </summary>
public sealed class OsFileLock : IFileLock
{
    private static readonly TimeSpan Retry = TimeSpan.FromMilliseconds(10);

    /// <inheritdoc />
    public IDisposable? TryTake(string path) => TryTake(path, FileMode.OpenOrCreate);

    /// <inheritdoc />
    public IDisposable? TryTakeExisting(string path) => TryTake(path, FileMode.Open);

    /// <summary>Takes the lock on the file opened as asked, or gives null when another process holds it.</summary>
    private static IDisposable? TryTake(string path, FileMode mode)
    {
        if (OperatingSystem.IsMacOS())
        {
            var noLock = new NoFileLockHoles(path);
            throw new PlatformNotSupportedException(MessageText.Format(AuditErrorMessage.NoFileLock, noLock));
        }

        // A file that isn't there, or can't be opened, throws here, never read as a lock someone holds.
        var file = new FileStream(path, mode, FileAccess.ReadWrite, FileShare.ReadWrite | FileShare.Delete);
        try
        {
            file.Lock(0, 1);
            return new Held(file);
        }
        catch (IOException)
        {
            // Another process holds it.
            file.Dispose();
            return null;
        }
        catch
        {
            file.Dispose();
            throw;
        }
    }

    /// <inheritdoc />
    public async Task<IDisposable> TakeAsync(string path, CancellationToken cancellationToken)
    {
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (TryTake(path) is { } held) return held;

            await Task.Delay(Retry, cancellationToken);
        }
    }

    /// <summary>A lock held: let go, then closed, since Windows may be slow to let go of a closed one.</summary>
    private sealed class Held(FileStream file) : IDisposable
    {
        /// <summary>Lets the lock go, and closes its file.</summary>
        public void Dispose()
        {
            try
            {
                // Only ever taken where the OS has the lock, so it is let go the same way.
                if (!OperatingSystem.IsMacOS()) file.Unlock(0, 1);
            }
            finally
            {
                file.Dispose();
            }
        }
    }
}
