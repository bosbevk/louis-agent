using LouisAgent.Abstractions.Tools.Listing;

namespace LouisAgent.Core.Tests.Abstractions.Listing;

/// <summary>
/// What the listing and search tools skip: build output and tool folders by name, folders only, and what the text
/// search reads, by its extension.
/// </summary>
public class WorkspaceFilterTests
{
    private string _root = null!;

    /// <summary>A folder named like build output, a source folder, and a file named like build output.</summary>
    [SetUp]
    public void SetUp()
    {
        _root = Path.Combine(Path.GetTempPath(), $"louis-agent-{Guid.NewGuid():N}");
        Directory.CreateDirectory(Path.Combine(_root, "bin"));
        Directory.CreateDirectory(Path.Combine(_root, "src"));
        File.WriteAllText(Path.Combine(_root, "obj"), "a file named like build output");
    }

    /// <summary>Takes the folders away again.</summary>
    [TearDown]
    public void TearDown() => Directory.Delete(_root, recursive: true);

    /// <summary>A folder is skipped by its name, a file with that name is not.</summary>
    [Test]
    public void ADirectoryNamedLikeBuildOutput_IsExcluded_AFileIsNot()
    {
        Assert.That(WorkspaceFilter.IsExcluded(Path.Combine(_root, "bin")), Is.True);
        Assert.That(WorkspaceFilter.IsExcluded(Path.Combine(_root, "src")), Is.False);
        Assert.That(WorkspaceFilter.IsExcluded(Path.Combine(_root, "obj")), Is.False,
            "only directories are excluded by name");
    }

    /// <summary>A name is skipped whatever its case.</summary>
    [Test]
    public void TheExcludedNames_IgnoreCase() =>
        Assert.That(new[] { "BIN", ".git", "node_modules" }.All(WorkspaceFilter.ExcludedDirectories.Contains), Is.True);

    /// <summary>No program can change what every tool skips, since the names can only be read.</summary>
    [Test]
    public void TheExcludedNames_CanOnlyBeRead() =>
        Assert.That(((ICollection<string>)WorkspaceFilter.ExcludedDirectories).IsReadOnly, Is.True);

    /// <summary>The text search reads source and docs, by extension, case ignored.</summary>
    [TestCase("a.cs", true)]
    [TestCase("a.MD", true)]
    [TestCase("a.png", false)]
    [TestCase("a", false)]
    public void OnlySourceAndDocumentationFiles_AreSearched(string name, bool searchable) =>
        Assert.That(WorkspaceFilter.IsSearchable(name), Is.EqualTo(searchable));
}
