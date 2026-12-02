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
    /// <summary>The files below the folder, as they are found.</summary>
    public static IEnumerable<string> EnumerateFiles(string folder)
    {
        var pending = new Stack<string>();
        pending.Push(folder);

        // Depth first; each entry is checked before the walk goes into it, so a link is never followed.
        while (pending.Count > 0)
        {
            foreach (string path in Directory.EnumerateFileSystemEntries(pending.Pop()))
            {
                if (WorkspaceFilter.IsExcluded(path)) continue;
                if (Directory.Exists(path))
                {
                    pending.Push(path);
                    continue;
                }

                yield return path;
            }
        }
    }
}
