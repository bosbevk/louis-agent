using System.Text;
using Microsoft.Win32.SafeHandles;

namespace LouisAgent.Abstractions.Guardrails.Workspace;

/// <summary>Opens a regular file beneath a workspace root and reads through the handle the platform checked.</summary>
public static class WorkspaceRead
{
    /// <summary>Opens a file without following links, or returns none when the path cannot safely be opened.</summary>
    public static FileStream? Open(string root, string file)
    {
        string relative = Path.GetRelativePath(root, file);
        if (relative == "." || Path.IsPathRooted(relative)) return null;
        string[] components = relative.Split(Path.DirectorySeparatorChar);
        if (components.Contains("..")) return null;

        SafeFileHandle? handle = OperatingSystem.IsLinux() ? LinuxWorkspaceRead.Open(root, relative)
            : OperatingSystem.IsWindows() ? WindowsWorkspaceRead.Open(root, components)
            : throw new PlatformNotSupportedException("Workspace file reads require a supported native opener.");
        if (handle is null) return null;
        try
        {
            return new FileStream(handle, FileAccess.Read);
        }
        catch
        {
            handle.Dispose();
            throw;
        }
    }

    /// <summary>Reads text as UTF-8 unless a byte-order mark identifies another encoding.</summary>
    public static StreamReader TextOf(FileStream stream) =>
        new(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
}
