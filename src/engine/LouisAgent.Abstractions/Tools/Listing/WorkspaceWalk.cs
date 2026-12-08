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

    /// <summary>
    /// The lines of a file the walk found below the root, none if the file or a folder between it and the root has
    /// become a link since. Asked as the file is opened, which shortens the window for a swap but can't close it.
    /// </summary>
    public static IEnumerable<string> ReadLines(string root, string file)
    {
        // An iterator, so the check runs on the first read, just before the file is opened, not when this is called.
        if (CrossesALink(root, file)) yield break;
        foreach (string line in File.ReadLines(file)) yield return line;
    }

    /// <summary>Whether the file, or any folder between it and the root, is a link.</summary>
    private static bool CrossesALink(string root, string file)
    {
        string top = Path.TrimEndingDirectorySeparator(Path.GetFullPath(root));
        for (string? at = Path.GetFullPath(file);
             at is not null && at.Length > top.Length;
             at = Path.GetDirectoryName(at))
        {
            if (WorkspaceFilter.IsLink(at)) return true;
        }

        return false;
    }

    /// <summary>
    /// The files below the folder, skipping only the folders named here, for a tool whose own words say what it
    /// skips. A link is never followed, whatever is named.
    /// </summary>
    public static IEnumerable<string> EnumerateFiles(string folder, IReadOnlySet<string> skipped)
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

                if (!skipped.Contains(Path.GetFileName(path))) pending.Push(path);
            }
        }
    }
}
