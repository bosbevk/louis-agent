using System.Runtime.Versioning;
using LouisAgent.Orchestrator.Startup;
using LouisAgent.Testing;
using LouisAgent.Testing.Secrets;

namespace LouisAgent.Orchestrator.IntegrationTests;

/// <summary>
/// Root writes its records in the state folder, so a link already in it, from a time the runner could write there,
/// stops the start, named: root would write through it to wherever it leads.
/// </summary>
[Category("Integration")]
public class StateFolderLinksTests
{
    /// <summary>This test's state folder, made fresh and removed after.</summary>
    private string _state = null!;

    /// <summary>A fresh state folder for each test.</summary>
    [SetUp]
    public void SetUp()
    {
        _state = Path.Combine(Path.GetTempPath(), $"state-links-{Guid.NewGuid():N}");
        Directory.CreateDirectory(Path.Combine(_state, "records"));
    }

    /// <summary>Removes the folder, a link in it without what it leads to.</summary>
    [TearDown]
    public void TearDown() => Directory.Delete(_state, recursive: true);

    /// <summary>A folder of plain files and folders lets the start go on.</summary>
    [Test]
    public void AFolderWithNoLink_LetsTheStartGoOn()
    {
        File.WriteAllText(Path.Combine(_state, "records", "processed.txt"), "one\n");

        Assert.That(() => StateFolderGuard.CheckNoLinks(_state), Throws.Nothing);
    }

    /// <summary>A link anywhere in it, deep down too, stops the start, naming it.</summary>
    [Test]
    public void ALinkInIt_StopsTheStart_NamingTheLink()
    {
        string link = Path.Combine(_state, "records", "decisions.jsonl");
        Link(link, Path.GetTempPath());

        Assert.That(() => StateFolderGuard.CheckNoLinks(_state),
            Throws.InvalidOperationException.With.Message.Contains(link));
    }

    /// <summary>
    /// A folder link that leads back up to the state folder is named and the check ends, since the walk never goes
    /// into a link; nothing under it is named, as nothing under it is gone through.
    /// </summary>
    [Test]
    public void AFolderLinkBackUp_IsNamed_AndNeverGoneInto()
    {
        string link = Path.Combine(_state, "records", "loop");
        Link(link, _state);

        var check = Task.Run(() => StateFolderGuard.CheckNoLinks(_state));
        bool ended = Task.WaitAny([check], TimeSpan.FromSeconds(10)) == 0;

        Assert.Multiple(() =>
        {
            Assert.That(ended, Is.True, "the check ends");
            var error = check.Exception?.InnerException;
            Assert.That(error, Is.InstanceOf<InvalidOperationException>());
            Assert.That(error?.Message, Does.Contain(link).And.Not.Contain(Path.Combine(link, "records")));
        });
    }

    /// <summary>
    /// A folder link two folders down, to a folder outside, is named, and what it leads to isn't walked.
    /// </summary>
    [Test]
    public void AFolderLinkDeepDown_IsNamed_AndWhatItLeadsToIsntWalked()
    {
        string outside = Path.Combine(Path.GetTempPath(), $"state-outside-{Guid.NewGuid():N}");
        Directory.CreateDirectory(Path.Combine(outside, "inner"));
        string deep = Path.Combine(_state, "records", "day");
        Directory.CreateDirectory(deep);
        string link = Path.Combine(deep, "elsewhere");

        try
        {
            Link(link, outside);
            Link(Path.Combine(outside, "inner", "another"), outside);

            Assert.That(() => StateFolderGuard.CheckNoLinks(_state),
                Throws.InvalidOperationException.With.Message.Contains(link)
                    .And.Message.Not.Contains("another"));
        }
        finally
        {
            Directory.Delete(outside, recursive: true);
        }
    }

    /// <summary>
    /// A reparse point .NET gives no target for, as Windows' app aliases are and as a link made inside a Linux
    /// container is, is a link to the check too, so the walk never goes into one it can't follow.
    /// </summary>
    [Test]
    [Platform(Include = "Win", Reason = "An app alias is a Windows reparse point.")]
    [SupportedOSPlatform("windows")]
    public void AReparsePointWithNoTarget_IsALink()
    {
        string aliases = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Microsoft", "WindowsApps");
        var alias = Directory.Exists(aliases)
            ? new DirectoryInfo(aliases).EnumerateFiles("*.exe").FirstOrDefault()
            : null;
        Outside.Tool(alias is not null, "This Windows has no app alias to hand the check");

        Assert.Multiple(() =>
        {
            Assert.That(alias!.Attributes.HasFlag(FileAttributes.ReparsePoint), Is.True);
            Assert.That(alias.LinkTarget, Is.Null, "a point .NET gives no target for");
            Assert.That(StateFolderGuard.IsLink(alias), Is.True);
        });
    }

    /// <summary>A folder in it the check can't read stops the start, since a link could lie inside unseen.</summary>
    [Test]
    [UnsupportedOSPlatform("windows")]
    public void AFolderItCantRead_StopsTheStart()
    {
        Outside.Tool(!OperatingSystem.IsWindows(), "A folder no one may read is made with a Unix mode");
        Outside.Tool(Environment.UserName != "root", "root reads every folder, so none is closed to it");
        string closed = Path.Combine(_state, "records", "closed");
        Directory.CreateDirectory(closed);
        File.SetUnixFileMode(closed, UnixFileMode.None);

        try
        {
            Assert.That(() => StateFolderGuard.CheckNoLinks(_state), Throws.InstanceOf<UnauthorizedAccessException>());
        }
        finally
        {
            File.SetUnixFileMode(closed, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }
    }

    /// <summary>A folder link: a junction on Windows, which needs no rights, else a symbolic link.</summary>
    private static void Link(string link, string target) => FolderLink.Make(link, target);
}
