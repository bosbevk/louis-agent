using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace LouisAgent.Abstractions.Guardrails.Workspace;

/// <summary>Windows checks each handle from a directory-relative open without traversing a reparse point.</summary>
internal static class WindowsWorkspaceRead
{
    private const uint ReadAttributes = 0x80;
    private const uint ReadData = 0x01;
    private const uint Traverse = 0x20;
    private const uint Synchronize = 0x100000;
    private const uint ShareReadWrite = 3;
    private const uint OpenExisting = 3;
    private const uint BackupSemantics = 0x02000000;
    private const uint CaseInsensitive = 0x40;
    private const uint SynchronousNoAlert = 0x20;
    private const uint OpenReparsePoint = 0x00200000;
    private const uint DirectoryFile = 1;
    private const uint NonDirectoryFile = 0x40;
    private const uint AttributeTagInfo = 9;
    private const uint DiskFile = 1;

    /// <summary>Opens a regular disk file relative to the root and returns the checked handle.</summary>
    public static SafeFileHandle? Open(string root, string[] components)
    {
        // Native relative names must describe one entry, never a stream or a reserved path prefix.
        if (components.Any(name => name.Length == 0 || name.Length > 255 || name.Contains(':'))) return null;
        using SafeFileHandle rootHandle = OpenRoot(root, Traverse | ReadAttributes, ShareReadWrite,
            0, OpenExisting, BackupSemantics, 0);
        if (rootHandle.IsInvalid) return null;

        var directories = new List<SafeFileHandle>();
        try
        {
            SafeFileHandle parent = rootHandle;
            for (int index = 0; index < components.Length - 1; index++)
            {
                SafeFileHandle? directory = OpenEntry(parent, components[index], directory: true);
                if (directory is null) return null;
                directories.Add(directory);
                parent = directory;
            }

            return OpenEntry(parent, components[^1], directory: false);
        }
        finally
        {
            foreach (SafeFileHandle directory in directories) directory.Dispose();
        }
    }

    /// <summary>Opens one entry and refuses reparse points and unexpected file types on that handle.</summary>
    private static SafeFileHandle? OpenEntry(SafeFileHandle parent, string name, bool directory)
    {
        nint text = Marshal.StringToHGlobalUni(name);
        nint unicode = Marshal.AllocHGlobal(Marshal.SizeOf<UnicodeName>());
        try
        {
            ushort length = checked((ushort)(name.Length * sizeof(char)));
            Marshal.StructureToPtr(new UnicodeName(length, (ushort)(length + sizeof(char)), text), unicode, false);
            var attributes = new ObjectAttributes(Marshal.SizeOf<ObjectAttributes>(), parent.DangerousGetHandle(),
                unicode, CaseInsensitive, 0, 0);
            uint access = ReadAttributes | Synchronize | (directory ? Traverse : ReadData);
            uint options = OpenReparsePoint | SynchronousNoAlert | (directory ? DirectoryFile : NonDirectoryFile);
            int status = OpenRelative(out SafeFileHandle opened, access, ref attributes, out _,
                0, 0, ShareReadWrite, 1, options, 0, 0);
            GC.KeepAlive(parent);
            if (status >= 0 && !opened.IsInvalid && IsExpected(opened, directory)) return opened;
            opened?.Dispose();
            return null;
        }
        finally
        {
            Marshal.FreeHGlobal(unicode);
            Marshal.FreeHGlobal(text);
        }
    }

    /// <summary>Checks that the opened entry is an ordinary directory or an ordinary disk file.</summary>
    private static bool IsExpected(SafeFileHandle handle, bool directory) =>
        GetType(handle) == DiskFile &&
        GetAttributes(handle, AttributeTagInfo, out AttributeTag tag, Marshal.SizeOf<AttributeTag>()) &&
        (tag.Attributes & FileAttributes.ReparsePoint) == 0 &&
        ((tag.Attributes & FileAttributes.Directory) != 0) == directory;

    /// <summary>A counted native Unicode name.</summary>
    [StructLayout(LayoutKind.Sequential)]
    private readonly record struct UnicodeName(ushort Length, ushort MaximumLength, nint Buffer);

    /// <summary>Native object attributes containing a parent directory handle and a relative name.</summary>
    [StructLayout(LayoutKind.Sequential)]
    private readonly record struct ObjectAttributes(int Length, nint Root, nint Name, uint Attributes,
        nint SecurityDescriptor, nint SecurityQualityOfService);

    /// <summary>The native status returned by an open.</summary>
    [StructLayout(LayoutKind.Sequential)]
    private readonly record struct IoStatus(nint Status, nuint Information);

    /// <summary>File attributes and the tag identifying a reparse point.</summary>
    [StructLayout(LayoutKind.Sequential)]
    private readonly record struct AttributeTag(FileAttributes Attributes, uint ReparseTag);

    /// <summary>Opens the configured root as a directory handle.</summary>
    [DllImport("kernel32.dll", EntryPoint = "CreateFileW", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern SafeFileHandle OpenRoot(string path, uint access, uint share, nint security,
        uint disposition, uint flags, nint template);

    /// <summary>Opens a single file or directory entry relative to an existing directory handle.</summary>
    [DllImport("ntdll.dll", EntryPoint = "NtCreateFile", ExactSpelling = true)]
    private static extern int OpenRelative(out SafeFileHandle handle, uint access, ref ObjectAttributes attributes,
        out IoStatus status, nint allocation, uint fileAttributes, uint share, uint disposition, uint options,
        nint extendedAttributes, uint extendedAttributesLength);

    /// <summary>Queries file attributes without reopening the path.</summary>
    [DllImport("kernel32.dll", EntryPoint = "GetFileInformationByHandleEx", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetAttributes(SafeFileHandle handle, uint information, out AttributeTag result,
        int size);

    /// <summary>Returns the kind of object this handle refers to.</summary>
    [DllImport("kernel32.dll", EntryPoint = "GetFileType", ExactSpelling = true)]
    private static extern uint GetType(SafeFileHandle handle);
}
