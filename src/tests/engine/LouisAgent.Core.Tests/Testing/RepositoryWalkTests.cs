using LouisAgent.Testing.Repository;

namespace LouisAgent.Core.Tests.Testing;

/// <summary>
/// A walk of the repository reads our own folders once: never build output, packages, git's own folder, or another
/// checkout inside it, and always the root, even when the root is a worktree itself.
/// </summary>
public class RepositoryWalkTests
{
    /// <summary>What a worktree's <c>.git</c> file holds: where its repository's history is kept.</summary>
    private const string GitFileText = "gitdir: elsewhere";

    /// <summary>The repository's own folders each tree here holds, and all a right walk finds in it.</summary>
    private static readonly string[] OurFolders = ["src", Path.Combine("src", "kept")];

    private string _root = "";

    /// <summary>A new empty folder for each test to build its tree in.</summary>
    [SetUp]
    public void MakeTheRoot() => _root = Directory.CreateTempSubdirectory("repository-walk-").FullName;

    /// <summary>Takes the tree away again.</summary>
    [TearDown]
    public void DeleteTheRoot() => Directory.Delete(_root, recursive: true);

    /// <summary>
    /// A folder with a <c>.git</c> file at its top is a worktree, and nothing in it is ours to read twice.
    /// </summary>
    [Test]
    public void AFolderHoldingAGitFile_IsLeftOut_WithEverythingUnderIt()
    {
        Folder("src", "kept");
        Folder("worktree", "src", "kept");
        File.WriteAllText(Path.Combine(_root, "worktree", ".git"), GitFileText);

        Assert.That(FoldersFound(), Is.EquivalentTo(OurFolders));
    }

    /// <summary>
    /// A folder with a <c>.git</c> folder at its top is a clone, another checkout, and is left out too.
    /// </summary>
    [Test]
    public void AFolderHoldingAGitFolder_IsLeftOut_WithEverythingUnderIt()
    {
        Folder("src", "kept");
        Folder("clone", ".git");
        Folder("clone", "src", "kept");

        Assert.That(FoldersFound(), Is.EquivalentTo(OurFolders));
    }

    /// <summary>
    /// Build output, packages and git's own folder are never walked into. They sit at the root here, since a
    /// <c>.git</c> folder anywhere below it would make its folder another checkout.
    /// </summary>
    [TestCase("bin")]
    [TestCase("obj")]
    [TestCase("node_modules")]
    [TestCase(".git")]
    public void AFolderNamedForBuildOutputPackagesOrGit_IsLeftOut(string name)
    {
        Folder("src", "kept");
        Folder(name, "inner");

        Assert.That(FoldersFound(), Is.EquivalentTo(OurFolders));
    }

    /// <summary>
    /// A test run inside a worktree starts at a root with its own <c>.git</c> file, and still reads it.
    /// </summary>
    [Test]
    public void ARootHoldingAGitFile_IsStillRead()
    {
        File.WriteAllText(Path.Combine(_root, ".git"), GitFileText);
        Folder("src", "kept");

        Assert.That(FoldersFound(), Is.EquivalentTo(OurFolders));
    }

    /// <summary>The files that match are found in the root and in a kept folder, never in another checkout.</summary>
    [Test]
    public void TheFilesFound_AreTheMatchingOnes_InTheRootAndTheKeptFolders()
    {
        Folder("src", "kept");
        Folder("worktree", "src");
        File.WriteAllText(Path.Combine(_root, "worktree", ".git"), GitFileText);
        foreach (string file in new[]
                 {
                     "README.md", Path.Combine("src", "kept", "notes.md"), Path.Combine("src", "kept", "notes.txt"),
                     Path.Combine("worktree", "src", "copy.md")
                 })
            File.WriteAllText(Path.Combine(_root, file), "");

        var found = RepositoryWalk.EnumerateFiles(_root, "*.md").Select(Relative);

        Assert.That(found, Is.EquivalentTo(new[] { "README.md", Path.Combine("src", "kept", "notes.md") }));
    }

    /// <summary>Makes the folder at these names below the root, and every folder on the way.</summary>
    private void Folder(params string[] names) => Directory.CreateDirectory(Path.Combine([_root, .. names]));

    /// <summary>The folders the walk finds, each as its path from the root.</summary>
    private IEnumerable<string> FoldersFound() => RepositoryWalk.EnumerateFolders(_root).Select(Relative);

    /// <summary>A path the walk found, as its path from the root.</summary>
    private string Relative(string path) => Path.GetRelativePath(_root, path);
}
