using LouisAgent.Web.Testing.Sites;

namespace LouisAgent.Web.Tests.Testing;

/// <summary>
/// A site's project is found wherever its repository keeps it, so a site in a repository of its own, such as Puls
/// under its src/, tests its look the way louis-agent's sites do.
/// </summary>
public class SiteProjectTests
{
    /// <summary>What a worktree's <c>.git</c> file holds: where its repository's history is kept.</summary>
    private const string GitFileText = "gitdir: elsewhere";

    private string _root = null!;

    /// <summary>A repository of its own for each test.</summary>
    [SetUp]
    public void MakeRepository() => _root = Directory.CreateTempSubdirectory("louis-site-project-").FullName;

    /// <summary>Deletes it, whatever happened.</summary>
    [TearDown]
    public void Tidy() => Directory.Delete(_root, recursive: true);

    /// <summary>A project at any depth is found, and a copy in build output is never taken for it.</summary>
    [Test]
    public void AProject_IsFoundAnywhereInItsRepository_ButNeverInBuildOutput()
    {
        string site = Directory.CreateDirectory(Path.Combine(_root, "src", "Shop.Web")).FullName;
        Directory.CreateDirectory(Path.Combine(_root, "src", "Shop.Web", "bin", "Debug", "Shop.Web"));
        Directory.CreateDirectory(Path.Combine(_root, "tests", "Shop.Web.Tests", "obj", "Shop.Web"));

        Assert.That(SiteProject.FindFolder("Shop.Web", _root), Is.EqualTo(site));
    }

    /// <summary>
    /// A worktree inside the repository holds a copy of every site, and the one found is always the repository's own.
    /// </summary>
    [Test]
    public void ASiteInAWorktreeToo_IsFoundInTheRepositoryItself()
    {
        string site = Directory.CreateDirectory(Path.Combine(_root, "src", "Shop.Web")).FullName;
        string worktree = Directory.CreateDirectory(Path.Combine(_root, ".claude", "worktrees", "other")).FullName;
        File.WriteAllText(Path.Combine(worktree, ".git"), GitFileText);
        Directory.CreateDirectory(Path.Combine(worktree, "src", "Shop.Web"));

        string? found = null;
        Assert.That(() => found = SiteProject.FindFolder("Shop.Web", _root), Throws.Nothing,
            "the site is found once, not once more in the worktree");
        Assert.That(found, Is.EqualTo(site));
    }

    /// <summary>louis-agent's own sites are still found where they are.</summary>
    [Test]
    public void ThisRepositorysSites_AreStillFound() =>
        Assert.That(Path.GetFileName(SiteProject.FindFolder("LouisAgent.Site")), Is.EqualTo("LouisAgent.Site"));
}
