using LouisAgent.Abstractions.Messages;
using LouisAgent.Core.Audit.Messages;
using LouisAgent.Core.Audit.Messages.Holes.Folders;

namespace LouisAgent.Core.Audit.Files;

/// <summary>An audit folder's one spelling, so every part of this process that keys on it finds the same one.</summary>
public static class AuditFolder
{
    /// <summary>Two spellings compared as the OS does: Windows ignores case, Linux tells cases apart.</summary>
    public static readonly StringComparer Comparer =
        OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;

    /// <summary>The folder's full path, with no separator at its end.</summary>
    public static string FullPath(string folder) => Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder));

    /// <summary>
    /// Refuses a folder that is a link, or lies under one, naming the first link from the folder up, so the record is
    /// never kept wherever a link leads. It is asked before anything is made or opened in the folder.
    /// </summary>
    public static void RefuseLinks(string full)
    {
        for (var at = new DirectoryInfo(full); at is not null; at = at.Parent)
        {
            if (!IsLink(at)) continue;

            var linked = new AuditFolderLinkedHoles(full, at.FullName);
            throw new InvalidOperationException(MessageText.Format(AuditErrorMessage.AuditFolderLinked, linked));
        }
    }

    // A link that leads nowhere names its target but isn't there, and a missing folder reads as every attribute at
    // once, so the reparse flag, a junction's mark on Windows, is asked only of a folder that is there.
    private static bool IsLink(DirectoryInfo folder) =>
        folder.LinkTarget is not null || (folder.Exists && folder.Attributes.HasFlag(FileAttributes.ReparsePoint));
}
