using System.Runtime.InteropServices;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Core.Audit.Messages;
using LouisAgent.Core.Audit.Messages.Holes;

namespace LouisAgent.Core.Audit.Platform;

/// <summary>
/// Syncs a folder through libc's <c>open</c> and <c>fsync</c> on Linux, where a file's own sync leaves its name in
/// the folder unsynced. Elsewhere it does nothing, and <see cref="AuditGuarantee"/> says a new name isn't established.
/// </summary>
public sealed class OsFolderSync : IFolderSync
{
    // O_RDONLY, and O_CLOEXEC so a child the agent starts never inherits the folder; the same on every Linux .NET runs.
    private const int ReadOnly = 0;
    private const int CloseOnExec = 0x80000;

    /// <inheritdoc />
    public void Sync(string folder)
    {
        if (!OperatingSystem.IsLinux()) return;

        int handle = OpenFolder(folder, ReadOnly | CloseOnExec);
        if (handle < 0) throw NotSynced(folder);

        try
        {
            if (SyncHandle(handle) != 0) throw NotSynced(folder);
        }
        finally
        {
            // A close that fails after the sync took leaves nothing unsynced, so its answer isn't needed.
            _ = CloseHandle(handle);
        }
    }

    /// <summary>The refusal, with the error the OS gave for the last call.</summary>
    private static IOException NotSynced(string folder)
    {
        var notSynced = new FolderNotSyncedHoles(folder, Marshal.GetLastPInvokeError());
        return new IOException(MessageText.Format(AuditErrorMessage.FolderNotSynced, notSynced));
    }

    /// <summary>libc's <c>open</c>, which opens a folder for reading as it does a file.</summary>
    [DllImport("libc", EntryPoint = "open", SetLastError = true)]
    private static extern int OpenFolder([MarshalAs(UnmanagedType.LPUTF8Str)] string path, int flags);

    /// <summary>libc's <c>fsync</c>: the folder's entries to the disk.</summary>
    [DllImport("libc", EntryPoint = "fsync", SetLastError = true)]
    private static extern int SyncHandle(int handle);

    /// <summary>libc's <c>close</c>.</summary>
    [DllImport("libc", EntryPoint = "close")]
    private static extern int CloseHandle(int handle);
}
