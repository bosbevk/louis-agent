using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace LouisAgent.Abstractions.Guardrails.Workspace;

/// <summary>Linux opens below a root descriptor and checks the returned descriptor before passing it to a reader.</summary>
internal static class LinuxWorkspaceRead
{
    private const long OpenAt2 = 437;
    private const int NoSuchSystemCall = 38;
    private const int CloseOnExec = 0x80000;
    private const int PathOnly = 0x200000;
    private const int NonBlocking = 0x800;
    private const int NoControllingTerminal = 0x100;
    private const ulong BeneathWithoutLinks = 0x08 | 0x04;
    private const int EmptyPath = 0x1000;
    private const uint FileType = 1;
    private const ushort TypeMask = 0xf000;
    private const ushort Regular = 0x8000;

    /// <summary>Opens an eligible file within the root, without blocking for a pipe writer.</summary>
    public static SafeFileHandle? Open(string root, string relative)
    {
        if (RuntimeInformation.ProcessArchitecture is not (Architecture.X64 or Architecture.Arm64))
            throw new PlatformNotSupportedException("Workspace reads require a supported Linux syscall ABI.");

        int directory = OpenRoot(root, PathOnly | CloseOnExec);
        if (directory < 0) return null;
        using var directoryHandle = new SafeFileHandle(directory, ownsHandle: true);
        var how = new OpenHow(NonBlocking | NoControllingTerminal | CloseOnExec, 0, BeneathWithoutLinks);
        long descriptor = OpenBelow(OpenAt2, directoryHandle, relative, ref how, (nuint)Marshal.SizeOf<OpenHow>());
        if (descriptor < 0)
        {
            if (Marshal.GetLastPInvokeError() == NoSuchSystemCall)
                throw new PlatformNotSupportedException("Workspace reads require Linux openat2.");
            return null;
        }

        var file = new SafeFileHandle((nint)descriptor, ownsHandle: true);
        if (Stat(file, "", EmptyPath, FileType, out Statx stat) == 0 &&
            (stat.Mask & FileType) != 0 && (stat.Mode & TypeMask) == Regular) return file;
        file.Dispose();
        return null;
    }

    /// <summary>The fixed-width Linux openat2 request layout.</summary>
    [StructLayout(LayoutKind.Sequential)]
    private readonly record struct OpenHow(ulong Flags, ulong Mode, ulong Resolve);

    /// <summary>The fixed Linux statx layout, with only the fields needed for the type check.</summary>
    [StructLayout(LayoutKind.Explicit, Size = 256)]
    private struct Statx
    {
        [FieldOffset(0)] public uint Mask;
        [FieldOffset(28)] public ushort Mode;
    }

    /// <summary>Opens the configured root as a directory descriptor.</summary>
    [DllImport("libc", EntryPoint = "open", SetLastError = true)]
    private static extern int OpenRoot([MarshalAs(UnmanagedType.LPUTF8Str)] string path, int flags);

    /// <summary>Opens a relative path with kernel-enforced traversal constraints.</summary>
    [DllImport("libc", EntryPoint = "syscall", SetLastError = true)]
    private static extern long OpenBelow(long syscall, SafeFileHandle root,
        [MarshalAs(UnmanagedType.LPUTF8Str)] string path, ref OpenHow how, nuint size);

    /// <summary>Reads the type from the opened descriptor.</summary>
    [DllImport("libc", EntryPoint = "statx", SetLastError = true)]
    private static extern int Stat(SafeFileHandle file, [MarshalAs(UnmanagedType.LPUTF8Str)] string path,
        int flags, uint mask, out Statx result);
}
