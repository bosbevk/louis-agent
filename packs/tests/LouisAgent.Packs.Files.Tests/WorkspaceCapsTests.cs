using LouisAgent.Composition.Web.Fetching;

namespace LouisAgent.Packs.Files.Tests;

/// <summary>
/// The files tools' caps are their own constants, and what they tell the model names each one from it: a file over
/// the one megabyte a read takes, a listing cut at its count, a find cut at its count.
/// </summary>
public class WorkspaceCapsTests
{
    private string _root = null!;

    /// <summary>An empty folder of the test's own.</summary>
    [SetUp]
    public void SetUp() => _root = Directory.CreateTempSubdirectory("files-caps-").FullName;

    /// <summary>Deletes it.</summary>
    [TearDown]
    public void TearDown() => Directory.Delete(_root, recursive: true);

    /// <summary>The read cap is exactly a megabyte: just over a million bytes is read; more is refused, named.</summary>
    [Test]
    public void AFileOverTheReadCap_IsRefused_NamingIt()
    {
        File.WriteAllText(Path.Combine(_root, "long.txt"), new string('x', 1_000_001));
        File.WriteAllText(Path.Combine(_root, "huge.txt"), new string('x', (int)WorkspaceFileTools.LargestRead + 1));
        var tools = new WorkspaceFileTools(_root);

        Assert.Multiple(() =>
        {
            Assert.That(tools.ReadWorkspaceFile("long.txt"), Has.Length.EqualTo(1_000_001));
            Assert.That(tools.ReadWorkspaceFile("huge.txt"),
                Does.Contain($"larger than the {new ByteSize(WorkspaceFileTools.LargestRead).Text} reading limit"));
        });
    }

    /// <summary>A listing stops at its cap and says the count it stopped at.</summary>
    [Test]
    public void AListing_StopsAtItsCap_NamingIt()
    {
        for (int i = 0; i <= WorkspaceBrowseTools.MostEntries; i++)
            File.WriteAllText(Path.Combine(_root, $"f{i:D4}.txt"), "");

        string listing = new WorkspaceBrowseTools(_root).ListWorkspaceFiles();

        Assert.That(listing, Does.EndWith($"[truncated at {WorkspaceBrowseTools.MostEntries} entries]"));
    }

    /// <summary>A find stops at its cap and says the count it stopped at.</summary>
    [Test]
    public void AFind_StopsAtItsCap_NamingIt()
    {
        for (int i = 0; i <= WorkspaceSearchTools.MostFiles; i++)
            File.WriteAllText(Path.Combine(_root, $"f{i:D4}.txt"), "");

        string found = new WorkspaceSearchTools(_root).FindFiles("*.txt");

        Assert.That(found.TrimEnd(), Does.EndWith($"[results truncated at {WorkspaceSearchTools.MostFiles} files]"));
    }
}
