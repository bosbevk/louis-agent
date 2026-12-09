using LouisAgent.Abstractions.Tools;
using LouisAgent.Abstractions.Tools.Git;

namespace LouisAgent.Packs.Files.Listing;

/// <summary>
/// The files git shows in a folder of a repository: the tracked ones and new ones, never what the repository ignores.
/// Outside a repository, or when git can't say, there is no list and a search reads every file, as it always has.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0004-arguments-as-data.md">ADR 0004: arguments as data</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0141-one-process-owns-the-skills.md">ADR 0141: one process owns the skills</seealso>
public static class RepositoryFiles
{
    /// <summary>How long git may take to list a folder before the search reads every file instead.</summary>
    private static readonly TimeSpan ListTimeout = TimeSpan.FromSeconds(10);

    /// <summary>What git's list is asked for: tracked and new files, without the ignored, split by NUL.</summary>
    private static readonly string[] ListArguments = ["ls-files", "--cached", "--others", "--exclude-standard", "-z"];

    /// <summary>Where git keeps a repository: a folder, or a file in a linked work tree.</summary>
    private const string GitEntry = ".git";

    /// <summary>
    /// The full paths of the files git shows in the folder, when the folder is in a repository at or below the
    /// workspace's root and git answered.
    /// </summary>
    public static bool TryList(string folder, string root, ChildAccount account, out IReadOnlySet<string> files)
    {
        files = new HashSet<string>();
        if (!InARepository(folder, root)) return false;

        // A read, so a file monitor the repository's configuration names never runs and the index is never written.
        var listed = ProcessRunner.RunStandardOutput("git", [.. GitReads.Switches, .. ListArguments], folder,
            ListTimeout, account, GitReads.Environment);
        if (listed.ExitCode != 0 || listed.TimedOut) return false;

        // Git names each file from the folder it ran in. Its diagnostics are kept apart from the NUL list.
        var comparer = OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;
        files = listed.Output.Split('\0')
            .Select(path => path.Trim('\r', '\n'))
            .Where(path => path.Length > 0)
            .Select(path => Path.GetFullPath(Path.Combine(folder, path)))
            .ToHashSet(comparer);
        return true;
    }

    /// <summary>
    /// Whether a <c>.git</c> sits in the folder or one above it, no higher than the workspace's root.
    /// </summary>
    private static bool InARepository(string folder, string root)
    {
        string top = Path.TrimEndingDirectorySeparator(Path.GetFullPath(root));
        for (var at = new DirectoryInfo(folder); at is not null; at = at.Parent)
        {
            if (Path.Exists(Path.Combine(at.FullName, GitEntry))) return true;
            if (string.Equals(Path.TrimEndingDirectorySeparator(at.FullName), top, StringComparison.Ordinal))
                return false;
        }

        return false;
    }
}
