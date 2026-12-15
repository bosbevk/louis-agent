using LouisAgent.Core.Config;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Hosting;
using LouisAgent.Core.Hosting.Audit;
using LouisAgent.Testing.Secrets;

namespace LouisAgent.Core.IntegrationTests.Audit;

/// <summary>
/// A host's default record is compared with its workspace once every link on the way is followed: a workspace
/// reached through a link whose target holds the record stops the host, and a loop of links stops it too. The links
/// are junctions on Windows and symbolic links elsewhere, made by a process of their own.
/// </summary>
[Category("Integration")]
public class AuditFolderInWorkspaceLinkTests
{
    /// <summary>The links a test made, deleted before the folders so the delete never follows one.</summary>
    private readonly List<string> _links = [];

    private string _base = "";

    /// <summary>Makes the temporary folder every case builds its folders and links in.</summary>
    [SetUp]
    public void MakeTheBase() =>
        _base = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), $"louis-agent-{Guid.NewGuid():N}")).FullName;

    /// <summary>Deletes the links, then the temporary folder.</summary>
    [TearDown]
    public void DeleteTheBase()
    {
        foreach (string link in _links) FolderLink.Remove(link);
        _links.Clear();
        Directory.Delete(_base, recursive: true);
    }

    /// <summary>
    /// A workspace named through a link, whose target holds the record's folder, stops the host, naming the workspace
    /// as it was given and where it leads, the record's folder once as it is no link, and nothing is made.
    /// </summary>
    [Test]
    public void AWorkspaceReachedThroughALink_HoldingTheRecord_StopsTheHost()
    {
        string real = Directory.CreateDirectory(Path.Combine(_base, "real")).FullName;
        string workspace = Link(Path.Combine(_base, "work"), real);
        string audit = Path.Combine(real, "audit");

        Assert.Multiple(() =>
        {
            Assert.That(() => Open(workspace, audit),
                Throws.InvalidOperationException.With.Message
                    .Contains($"{audit}, from Agent:AuditDirectory, lies inside Agent:WorkspaceRoot {workspace}, which leads to {real}, so"));
            Assert.That(Directory.Exists(audit), Is.False);
        });
    }

    /// <summary>
    /// A workspace that is a link into a folder of its own can't be followed, since every read under it loops, so the
    /// host stops, naming the workspace.
    /// </summary>
    [Test]
    public void AWorkspaceThatLeadsIntoItself_StopsTheHost_NamingIt()
    {
        string workspace = Path.Combine(_base, "loop");
        Link(workspace, Path.Combine(workspace, "inner"));

        Assert.That(() => Open(workspace, Path.Combine(_base, "audit")),
            Throws.InvalidOperationException.With.Message.Contains("couldn't be followed to where it leads"));
    }

    /// <summary>
    /// A workspace under a link that leads to itself can't be followed either, so the host stops, naming the
    /// workspace.
    /// </summary>
    [Test]
    public void AWorkspaceUnderALinkToItself_StopsTheHost_NamingIt()
    {
        string self = Path.Combine(_base, "self");
        Link(self, self);
        string workspace = Path.Combine(self, "work");

        Assert.That(() => Open(workspace, Path.Combine(_base, "audit")),
            Throws.InvalidOperationException.With.Message.Contains($"{workspace} couldn't be followed to where it leads"));
    }

    /// <summary>Opens the host's default record in the folder, beside this workspace.</summary>
    private static void Open(string workspace, string audit)
    {
        var agent = new AgentOptions
        {
            WorkspaceRoot = workspace,
            AuditDirectory = audit
        };
        AuditRecord.Open(agent, new HostLimits(), HostServices.None);
    }

    /// <summary>Makes a link to the target, kept to be deleted first.</summary>
    private string Link(string link, string target)
    {
        FolderLink.Make(link, target);
        _links.Add(link);
        return link;
    }
}
