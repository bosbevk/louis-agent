using LouisAgent.Abstractions.Tools.Listing;
using LouisAgent.Testing.Secrets;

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

    /// <summary>A workspace with one file, and a folder beside it, outside, with a secret.</summary>
    [SetUp]
    public void MakeTheBase()
    {
        _base = Path.Combine(Path.GetTempPath(), $"louis-agent-{Guid.NewGuid():N}");
        Directory.CreateDirectory(Path.Combine(_base, "workspace", "src"));
        Directory.CreateDirectory(Path.Combine(_base, "outside"));
        File.WriteAllText(Path.Combine(_base, "workspace", "src", "inside.txt"), "");
        File.WriteAllText(Path.Combine(_base, "outside", "secret.txt"), "");
    }

    /// <summary>Takes the links away first, then the folders.</summary>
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

    /// <summary>
    /// A folder the walk found, swapped for a link while it waits its turn, is not walked through: the walk asks
    /// again just before it looks inside.
    /// </summary>
    [Test]
    public void AFolderSwappedForALink_WhileItWaits_IsNotWalkedThrough()
    {
        string workspace = Path.Combine(_base, "workspace", "two-folders");
        foreach (string folder in new[] { "one", "two" })
        {
            Directory.CreateDirectory(Path.Combine(workspace, folder));
            File.WriteAllText(Path.Combine(workspace, folder, $"{folder}.txt"), "");
        }

        // The walk finds both folders, then goes into one; the other waits, and is swapped for a link then.
        using var walk = WorkspaceWalk.EnumerateFiles(workspace).GetEnumerator();
        Assert.That(walk.MoveNext(), Is.True);
        string waiting = Path.GetFileName(Path.GetDirectoryName(walk.Current)) == "one" ? "two" : "one";
        Directory.Move(Path.Combine(workspace, waiting), Path.Combine(_base, "moved"));
        FolderLink.Make(Path.Combine(workspace, waiting), Path.Combine(_base, "outside"));
        _links.Add(Path.Combine(workspace, waiting));

        var rest = new List<string>();
        while (walk.MoveNext()) rest.Add(Path.GetFileName(walk.Current));

        Assert.That(rest, Is.Empty, "nothing behind the link is found");
    }

    /// <summary>
    /// A file the walk found, swapped for a link to a file outside before it is read, is not read through: the read
    /// asks again just before it opens the file.
    /// </summary>
    [Test]
    public void AFileSwappedForALink_BeforeItIsRead_IsNotReadThrough()
    {
        string workspace = Path.Combine(_base, "workspace", "src");
        File.WriteAllText(Path.Combine(_base, "outside", "secret.txt"), "the outside secret\n");
        string found = WorkspaceWalk.EnumerateFiles(workspace).Single();

        File.Move(found, Path.Combine(_base, "moved.txt"));
        Link(found, Path.Combine(_base, "outside", "secret.txt"), toAFile: true);

        Assert.That(WorkspaceWalk.ReadLines(Path.Combine(_base, "workspace"), found), Is.Empty);
    }

    /// <summary>
    /// A file the walk found, whose folder is swapped for a link to a folder outside after the read was asked for but
    /// before it is opened, is not read through: every folder between the workspace and the file is asked at the open.
    /// </summary>
    [Test]
    public void AFileWhoseFolderIsSwappedForALink_BeforeItIsOpened_IsNotReadThrough()
    {
        string workspace = Path.Combine(_base, "workspace");
        string found = WorkspaceWalk.EnumerateFiles(workspace).Single();
        var lines = WorkspaceWalk.ReadLines(workspace, found);

        // The read is asked for; then the file's folder becomes a link to one outside, holding a file of its name.
        File.WriteAllText(Path.Combine(_base, "outside", "inside.txt"), "the outside secret\n");
        Directory.Move(Path.Combine(workspace, "src"), Path.Combine(_base, "moved"));
        FolderLink.Make(Path.Combine(workspace, "src"), Path.Combine(_base, "outside"));
        _links.Add(Path.Combine(workspace, "src"));

        Assert.That(lines, Is.Empty);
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
