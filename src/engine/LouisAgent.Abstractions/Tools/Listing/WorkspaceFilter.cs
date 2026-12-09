using System.Collections.Frozen;

namespace LouisAgent.Abstractions.Tools.Listing;

/// <summary>
/// What the listing and search tools skip, build output and tool folders by name, and what the text search reads, by
/// extension.
/// </summary>
public static class WorkspaceFilter
{
    /// <summary>
    /// The folders the tools skip unless a tool names its own. A <c>packages</c> folder isn't one: source lives in one
    /// in a monorepo, and NuGet's packages sit outside the workspace or in a folder git ignores.
    /// </summary>
    public static readonly IReadOnlySet<string> ExcludedDirectories =
        new[] { ".git", ".idea", ".vs", "bin", "obj", "node_modules" }
            .ToFrozenSet(StringComparer.OrdinalIgnoreCase);

    private static readonly HashSet<string> SearchableExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".cs",
        ".csproj",
        ".sln",
        ".props",
        ".targets",
        ".json",
        ".md",
        ".yml",
        ".yaml",
        ".ts",
        ".tsx",
        ".js",
        ".jsx",
        ".py",
        ".go",
        ".rs",
        ".java",
        ".xml",
        ".config",
        ".txt"
    };

    /// <summary>A symbolic link, or a directory named like build output or a tool's folder.</summary>
    public static bool IsExcluded(string path) =>
        IsLink(path) || (Directory.Exists(path) && ExcludedDirectories.Contains(Path.GetFileName(path)));

    /// <summary>A symbolic link or a junction, which a walk never goes through.</summary>
    public static bool IsLink(string path) => (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0;

    /// <summary>A source or documentation file, by its extension.</summary>
    public static bool IsSearchable(string path) => SearchableExtensions.Contains(Path.GetExtension(path));
}
