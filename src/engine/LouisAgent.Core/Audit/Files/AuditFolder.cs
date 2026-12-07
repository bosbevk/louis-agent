namespace LouisAgent.Core.Audit.Files;

/// <summary>An audit folder's one spelling, so every part of this process that keys on it finds the same one.</summary>
public static class AuditFolder
{
    /// <summary>Two spellings compared as the OS does: Windows ignores case, Linux tells cases apart.</summary>
    public static readonly StringComparer Comparer =
        OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;

    /// <summary>The folder's full path, with no separator at its end.</summary>
    public static string FullPath(string folder) => Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder));
}
