using LouisAgent.Packs.Docs.Tools;
using LouisAgent.Testing.Secrets;

namespace LouisAgent.Packs.Docs.IntegrationTests.Tools;

/// <summary>
/// A search of the docs never goes through a link to a folder outside them. The link is a junction on Windows and a
/// symbolic link elsewhere, so this runs on every machine.
/// </summary>
[Category("Integration")]
public class SearchDocsLinkTests
{
    private string _base = "";

    /// <summary>A docs folder with one doc, and a folder beside it with a doc of its own.</summary>
    [SetUp]
    public void MakeTheFolders()
    {
        _base = Directory.CreateTempSubdirectory("docs-link-").FullName;
        Directory.CreateDirectory(Path.Combine(_base, "docs"));
        Directory.CreateDirectory(Path.Combine(_base, "outside"));
        File.WriteAllText(Path.Combine(_base, "docs", "inside.md"), "The inside plan.\n");
        File.WriteAllText(Path.Combine(_base, "outside", "secret.md"), "The outside plan.\n");
    }

    /// <summary>The link goes first, so deleting the folders never follows it.</summary>
    [TearDown]
    public void DeleteTheFolders()
    {
        string link = Path.Combine(_base, "docs", "linked");
        if (Directory.Exists(link)) FolderLink.Remove(link);
        Directory.Delete(_base, recursive: true);
    }

    /// <summary>A link inside the docs to a folder outside them is not searched through.</summary>
    [Test]
    public void ASearch_DoesNotFollowALink_OutOfTheDocs()
    {
        string docs = Path.Combine(_base, "docs");
        FolderLink.Make(Path.Combine(docs, "linked"), Path.Combine(_base, "outside"));

        string found = new DocsTools(docs).SearchDocs("plan");

        Assert.That(found, Is.EqualTo("inside.md:1: The inside plan."));
    }
}
