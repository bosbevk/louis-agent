namespace LouisAgent.Testing.Repository;

/// <summary>
/// Walks the repository's own folders and files, never through a link, leaving out build output, packages, git's own
/// folder and any other checkout inside, such as a worktree: a second working copy of the repository, with a
/// <c>.git</c> file at its top. The root is always read, even when it is a worktree itself, so a test run from one
/// reads the same files as from the main checkout.
/// </summary>
public static class RepositoryWalk
{
    /// <summary>What a checkout holds at its top: a folder in a clone, a file in a worktree.</summary>
    private const string CheckoutMarker = ".git";

    /// <summary>The folders a build, a package manager or git fills, never a project of ours.</summary>
    private static readonly HashSet<string> ToolFolderNames = ["bin", "obj", "node_modules", CheckoutMarker];

    /// <summary>Every folder below the root that is the repository's own, depth first.</summary>
    public static IEnumerable<string> EnumerateFolders(string root)
    {
        foreach (string child in Directory.EnumerateDirectories(root))
        {
            if (!IsOurs(child)) continue;
            yield return child;
            foreach (string below in EnumerateFolders(child)) yield return below;
        }
    }

    /// <summary>The files matching the pattern, such as <c>*.md</c>, in the root and in its own folders.</summary>
    public static IEnumerable<string> EnumerateFiles(string root, string pattern) =>
        EnumerateFolders(root).Prepend(root)
            .SelectMany(folder => Directory.EnumerateFiles(folder, pattern))
            .Where(file => !IsLink(file));

    /// <summary>
    /// A folder is the repository's own unless it is a link, a tool's, or the top of another checkout.
    /// </summary>
    private static bool IsOurs(string folder) =>
        !IsLink(folder) && !ToolFolderNames.Contains(Path.GetFileName(folder)) &&
        !Path.Exists(Path.Combine(folder, CheckoutMarker));

    /// <summary>A link leads somewhere else, so the walk never goes through one.</summary>
    private static bool IsLink(string path) => File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint);
}
