using LouisAgent.Abstractions.Guardrails.Workspace;

namespace LouisAgent.Abstractions.Tools.Listing;

/// <summary>
/// Every file below a folder of the workspace, never through a link or into a folder the tools skip, so a walk stays
/// inside the workspace and a link loop can't keep it going.
/// </summary>
/// <remarks>
/// Iterator: the files come one at a time as the walk finds them, so a search that has enough stops the walk there,
/// and every tool that walks the tree keeps the workspace's edge by the same check.
/// </remarks>
public static class WorkspaceWalk
{
    /// <summary>The files below the folder, as they are found, skipping the folders the tools skip.</summary>
    public static IEnumerable<string> EnumerateFiles(string folder) =>
        EnumerateFiles(folder, WorkspaceFilter.ExcludedDirectories);

    /// <summary>The lines of a regular file opened inside the root.</summary>
    public static IEnumerable<string> ReadLines(string root, string file) => ReadLines(root, file, long.MaxValue);

    /// <summary>The lines of a regular file opened inside the root, skipping files above the supplied byte limit.</summary>
    public static IEnumerable<string> ReadLines(string root, string file, long maximumBytes)
    {
        using FileStream? stream = WorkspaceRead.Open(root, file);
        if (stream is null || stream.Length > maximumBytes) yield break;
        using StreamReader reader = WorkspaceRead.TextOf(stream);
        while (reader.ReadLine() is { } line) yield return line;
    }

    /// <summary>
    /// The files below the folder, skipping only the folders named here, for a tool whose own words say what it
    /// skips. A link is never followed, whatever is named.
    /// </summary>
    public static IEnumerable<string> EnumerateFiles(string folder, IReadOnlySet<string> skipped)
        => Walk(folder, skipped, null);

    /// <summary>Walks only directories with a listed descendant, yielding only files present in that list.</summary>
    public static IEnumerable<string> EnumerateListedFiles(string folder, IReadOnlySet<string> listed)
    {
        var comparer = OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;
        var directories = new HashSet<string>(comparer);
        string root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder));
        foreach (string file in listed)
        {
            string relative = Path.GetRelativePath(root, file);
            if (Path.IsPathRooted(relative) || relative == ".." ||
                relative.StartsWith($"..{Path.DirectorySeparatorChar}", StringComparison.Ordinal)) continue;
            for (string? directory = Path.GetDirectoryName(file);
                 directory is not null && !comparer.Equals(directory, root) && directories.Add(directory);
                 directory = Path.GetDirectoryName(directory))
            {
            }
        }

        return Walk(folder, WorkspaceFilter.ExcludedDirectories, directories).Where(listed.Contains);
    }

    /// <summary>Visits ordinary directories admitted by both the exclusions and the optional directory list.</summary>
    private static IEnumerable<string> Walk(string folder, IReadOnlySet<string> skipped,
        IReadOnlySet<string>? directories)
    {
        var pending = new Stack<string>();
        pending.Push(folder);

        // Depth first; each entry is checked before the walk goes into it, so a link is never followed.
        while (pending.Count > 0)
        {
            string next = pending.Pop();
            // A folder found earlier is asked again just before it is opened, since it may be a link by now.
            if (next != folder && WorkspaceFilter.IsLink(next)) continue;

            foreach (string path in Directory.EnumerateFileSystemEntries(next))
            {
                if (WorkspaceFilter.IsLink(path)) continue;
                if (!Directory.Exists(path))
                {
                    yield return path;
                    continue;
                }

                if (!skipped.Contains(Path.GetFileName(path)) && (directories is null || directories.Contains(path)))
                    pending.Push(path);
            }
        }
    }
}
