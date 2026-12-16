using LouisAgent.Testing.Repository;

namespace LouisAgent.Core.Tests;

/// <summary>
/// A project's own C# files, for the rule tests that read source as text. Two of them listed a project's files
/// the same way, so the listing is here once (ADR 0123).
/// </summary>
internal static class ProjectSources
{
    /// <summary>
    /// Every C# file of a project, with its path under the repo, forward slashes on every platform, and its text.
    /// What a build wrote, in <c>bin</c> and <c>obj</c>, and any other checkout inside, are left out
    /// (<see cref="RepositoryWalk"/>).
    /// </summary>
    public static List<(string Path, string Text)> Of(string project) =>
    [
        .. RepositoryWalk.EnumerateFiles(Path.Combine(TestPaths.RepoRoot, project), "*.cs")
            .Select(file => Path.GetRelativePath(TestPaths.RepoRoot, file).Replace(Path.DirectorySeparatorChar, '/'))
            .Select(file => (file, File.ReadAllText(Path.Combine(TestPaths.RepoRoot, file))))
    ];
}
