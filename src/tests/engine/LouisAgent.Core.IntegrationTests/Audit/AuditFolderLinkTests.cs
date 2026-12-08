using LouisAgent.Core.Audit.Files;
using LouisAgent.Core.Audit.Platform;
using LouisAgent.Core.Audit.Verification;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Testing.Secrets;

namespace LouisAgent.Core.IntegrationTests.Audit;

/// <summary>
/// The file store never keeps the record where a link leads: a folder that is a link, or lies under one, is refused
/// before anything is made or opened, naming the link. The links are junctions on Windows and symbolic links
/// elsewhere, made by a process of their own.
/// </summary>
[Category("Integration")]
public class AuditFolderLinkTests
{
    /// <summary>The links a test made, deleted before the folders so the delete never follows one.</summary>
    private readonly List<string> _links = [];

    private string _base = "";
    private string _elsewhere = "";

    [SetUp]
    public void MakeTheBase()
    {
        _base = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), $"louis-agent-{Guid.NewGuid():N}")).FullName;
        _elsewhere = Directory.CreateDirectory(Path.Combine(_base, "elsewhere")).FullName;
    }

    [TearDown]
    public void DeleteTheBase()
    {
        foreach (string link in _links) FolderLink.Remove(link);
        _links.Clear();
        Directory.Delete(_base, recursive: true);
    }

    /// <summary>A folder that is itself a link is refused, naming it, and nothing is made where it leads.</summary>
    [Test]
    public void AFolderThatIsALink_IsRefused_NamingIt()
    {
        string audit = Link(Path.Combine(_base, "audit"), _elsewhere);

        Assert.Multiple(() =>
        {
            Assert.That(() => Open(audit),
                Throws.InvalidOperationException.With.Message.Contains($"{audit} is a link"));
            Assert.That(Directory.EnumerateFileSystemEntries(_elsewhere), Is.Empty);
        });
    }

    /// <summary>A folder under a linked parent is refused, naming the parent, though it is no link itself.</summary>
    [Test]
    public void AFolderUnderALinkedParent_IsRefused_NamingTheParent()
    {
        string logs = Link(Path.Combine(_base, "logs"), _elsewhere);

        Assert.Multiple(() =>
        {
            Assert.That(() => Open(Path.Combine(logs, "audit")),
                Throws.InvalidOperationException.With.Message.Contains($"{logs} is a link"));
            Assert.That(Directory.EnumerateFileSystemEntries(_elsewhere), Is.Empty);
        });
    }

    /// <summary>A link leading nowhere is refused too, so the store never makes the folder it leads to.</summary>
    [Test]
    public void ALinkLeadingNowhere_IsRefused()
    {
        string audit = Link(Path.Combine(_base, "audit"), Path.Combine(_base, "gone"));

        Assert.Multiple(() =>
        {
            Assert.That(() => Open(audit),
                Throws.InvalidOperationException.With.Message.Contains($"{audit} is a link"));
            Assert.That(Directory.Exists(Path.Combine(_base, "gone")), Is.False);
        });
    }

    /// <summary>
    /// A format's folder that is a link, one leading nowhere among them, is refused by the store and the verifier
    /// alike, naming it, and nothing is made or read where it leads.
    /// </summary>
    [TestCase(true, TestName = "A format folder linked to another folder")]
    [TestCase(false, TestName = "A format folder linked to nowhere")]
    public void AFormatsFolderThatIsALink_IsRefused_ByTheStoreAndTheVerifier(bool leadsSomewhere)
    {
        string audit = Directory.CreateDirectory(Path.Combine(_base, "audit")).FullName;
        string target = leadsSomewhere ? _elsewhere : Path.Combine(_base, "gone");
        string format = Link(AuditFormat.FolderIn(audit), target);

        Assert.Multiple(() =>
        {
            Assert.That(() => Open(audit),
                Throws.InvalidOperationException.With.Message.Contains($"{format} is a link"));
            Assert.That(() => AuditVerifier.Verify(audit),
                Throws.InvalidOperationException.With.Message.Contains($"{format} is a link"));
            Assert.That(Directory.EnumerateFileSystemEntries(_elsewhere), Is.Empty);
            Assert.That(Directory.Exists(Path.Combine(_base, "gone")), Is.False);
        });
    }

    /// <summary>Opens the default store on the folder, with this OS's lock and sync.</summary>
    private static AuditFileStore Open(string folder) =>
        AuditFileStore.Create(folder, new OsFileLock(), new OsFolderSync(), TimeProvider.System, new HostLimits());

    /// <summary>Makes a link to the target, kept to be deleted first.</summary>
    private string Link(string link, string target)
    {
        FolderLink.Make(link, target);
        _links.Add(link);
        return link;
    }
}
