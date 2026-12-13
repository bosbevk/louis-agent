using LouisAgent.Testing.Repository;
using LouisAgent.Testing.Secrets;

namespace LouisAgent.Core.IntegrationTests.Testing;

/// <summary>
/// A walk of the repository never goes through a link, to a folder or to a file. A machine that can't make a file's
/// symbolic link, such as Windows without Developer Mode, skips that one, and CI's Linux runs it.
/// </summary>
[Category("Integration")]
public class RepositoryWalkLinkTests
{
    /// <summary>The folders a right walk finds in the repository here.</summary>
    private static readonly string[] OurFolders = ["src", Path.Combine("src", "kept")];

    /// <summary>The links a test made, taken away before the folders so the delete never follows one.</summary>
    private readonly List<string> _folderLinks = [];

    private string _base = "";
    private string _repo = "";
    private string _outside = "";

    /// <summary>A repository with one folder, and a folder beside it, outside, with a folder and a file.</summary>
    [SetUp]
    public void MakeTheBase()
    {
        _base = Directory.CreateTempSubdirectory("repository-walk-link-").FullName;
        _repo = Path.Combine(_base, "repo");
        _outside = Path.Combine(_base, "outside");
        Directory.CreateDirectory(Path.Combine(_repo, "src", "kept"));
        Directory.CreateDirectory(Path.Combine(_outside, "inner"));
        File.WriteAllText(Path.Combine(_outside, "notes.md"), "");
    }

    /// <summary>Takes the links away first, then the folders.</summary>
    [TearDown]
    public void DeleteTheBase()
    {
        foreach (string link in _folderLinks) FolderLink.Remove(link);

        _folderLinks.Clear();
        Directory.Delete(_base, recursive: true);
    }

    /// <summary>A link inside the repository to a folder outside it is not walked through.</summary>
    [Test]
    public void AFolderLink_IsNotWalkedThrough()
    {
        string link = Path.Combine(_repo, "src", "linked");
        FolderLink.Make(link, _outside);
        _folderLinks.Add(link);

        var found = RepositoryWalk.EnumerateFolders(_repo).Select(folder => Path.GetRelativePath(_repo, folder));

        Assert.That(found, Is.EquivalentTo(OurFolders));
    }

    /// <summary>A link to a file outside the repository is not found, while a real file beside it is.</summary>
    [Test]
    public void AFileLink_IsNotFound()
    {
        File.WriteAllText(Path.Combine(_repo, "real.md"), "");
        MakeTheFileLink(Path.Combine(_repo, "linked.md"), Path.Combine(_outside, "notes.md"));

        var found = RepositoryWalk.EnumerateFiles(_repo, "*.md").Select(Path.GetFileName);

        Assert.That(found, Is.EqualTo(new[] { "real.md" }));
    }

    /// <summary>Makes the link to a file, or skips the test where this machine can't.</summary>
    private static void MakeTheFileLink(string link, string target)
    {
        bool made;
        try
        {
            File.CreateSymbolicLink(link, target);
            made = true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            made = false;
        }

        Outside.Tool(made, "This machine can't make a symbolic link (Windows needs Developer Mode for one)");
    }
}
