using LouisAgent.Abstractions.Tools.Listing;

namespace LouisAgent.Core.IntegrationTests.Abstractions.Listing;

/// <summary>
/// A walk of the workspace never goes through a link: not to a folder or a file outside it, and not round a loop. A
/// machine that can't make a symbolic link, such as Windows without Developer Mode, skips these, and CI's Linux runs
/// them.
/// </summary>
[Category("Integration")]
public class WorkspaceWalkLinkTests
{
    /// <summary>More files than a walk of these small folders could find, so a walk round a loop still ends.</summary>
    private const int MoreThanThere = 1000;

    /// <summary>The links a test made, deleted before the folders so the delete never follows one.</summary>
    private readonly List<string> _links = [];

    private string _base = "";

    [SetUp]
    public void MakeTheBase()
    {
        _base = Path.Combine(Path.GetTempPath(), $"louis-agent-{Guid.NewGuid():N}");
        Directory.CreateDirectory(Path.Combine(_base, "workspace", "src"));
        Directory.CreateDirectory(Path.Combine(_base, "outside"));
        File.WriteAllText(Path.Combine(_base, "workspace", "src", "inside.txt"), "");
        File.WriteAllText(Path.Combine(_base, "outside", "secret.txt"), "");
    }

    [TearDown]
    public void DeleteTheBase()
    {
        foreach (string link in _links)
        {
            if (Directory.Exists(link)) Directory.Delete(link);
            else File.Delete(link);
        }

        _links.Clear();
        Directory.Delete(_base, recursive: true);
    }

    /// <summary>A link inside the workspace to a folder outside it is not walked through.</summary>
    [Test]
    public void AWalk_DoesNotFollowALink_OutOfTheWorkspace()
    {
        string workspace = Path.Combine(_base, "workspace");
        Link(Path.Combine(workspace, "linked"), Path.Combine(_base, "outside"));

        var found = WorkspaceWalk.EnumerateFiles(workspace).Take(MoreThanThere).Select(Path.GetFileName);

        Assert.That(found, Is.EqualTo(new[] { "inside.txt" }));
    }

    /// <summary>A link back up to the workspace is not a loop the walk goes round.</summary>
    [Test]
    public void AWalk_ThroughALinkLoop_FindsEachFileOnce()
    {
        string workspace = Path.Combine(_base, "workspace");
        Link(Path.Combine(workspace, "src", "loop"), workspace);

        var found = WorkspaceWalk.EnumerateFiles(workspace).Take(MoreThanThere).Select(Path.GetFileName);

        Assert.That(found, Is.EqualTo(new[] { "inside.txt" }));
    }

    /// <summary>A link to one file outside the workspace, named like a doc, is never found.</summary>
    [Test]
    public void AWalk_DoesNotYieldALinkToAFile()
    {
        string workspace = Path.Combine(_base, "workspace");
        Link(Path.Combine(workspace, "notes.md"), Path.Combine(_base, "outside", "secret.txt"), toAFile: true);

        var found = WorkspaceWalk.EnumerateFiles(workspace).Take(MoreThanThere).Select(Path.GetFileName);

        Assert.That(found, Is.EqualTo(new[] { "inside.txt" }));
    }

    /// <summary>Makes the link, or skips the test where this machine can't.</summary>
    private void Link(string link, string target, bool toAFile = false)
    {
        bool made;
        try
        {
            if (toAFile) File.CreateSymbolicLink(link, target);
            else Directory.CreateSymbolicLink(link, target);
            _links.Add(link);
            made = true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            made = false;
        }

        Outside.Tool(made, "This machine can't make a symbolic link (Windows needs Developer Mode for one)");
    }
}
