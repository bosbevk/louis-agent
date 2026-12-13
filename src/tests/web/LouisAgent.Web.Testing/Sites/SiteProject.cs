using LouisAgent.Testing;
using LouisAgent.Testing.Repository;

namespace LouisAgent.Web.Testing.Sites;

/// <summary>
/// Where a site lives on disk, by its project's name, wherever its repository keeps it: a demo's, the framework's own,
/// or a site in a repository of its own, such as Puls under its src/.
/// </summary>
public static class SiteProject
{
    /// <summary>
    /// The site's project folder in this repository, such as the one <c>LouisAgent.Starter</c> is in.
    /// </summary>
    public static string FindFolder(string project) => FindFolder(project, TestPaths.RepoRoot);

    /// <summary>
    /// The site's project folder in the repository at this root, never a copy in another checkout inside it; there
    /// must be exactly one.
    /// </summary>
    public static string FindFolder(string project, string root) =>
        RepositoryWalk.EnumerateFolders(root).Single(folder => Path.GetFileName(folder) == project);
}
