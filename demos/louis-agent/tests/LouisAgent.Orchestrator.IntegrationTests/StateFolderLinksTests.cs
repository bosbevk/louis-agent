using System.Net.Sockets;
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

    /// <summary>
    /// A state folder that is itself a link stops the start, naming it: root would write through it to wherever it
    /// leads, though nothing inside is a link.
    /// </summary>
    [Test]
    public void AStateFolderThatIsALink_StopsTheStart_NamingIt()
    {
        string real = Path.Combine(Path.GetTempPath(), $"state-real-{Guid.NewGuid():N}");
        string linked = Path.Combine(Path.GetTempPath(), $"state-linked-{Guid.NewGuid():N}");
        Directory.CreateDirectory(Path.Combine(real, "records"));

        try
        {
            Link(linked, real);

            Assert.That(() => StateFolderGuard.CheckNoLinks(linked),
                Throws.InvalidOperationException.With.Message.Contains($"{linked} is itself a link")
                    .And.Message.Not.Contains("find "));
        }
        finally
        {
            Directory.Delete(linked);
            Directory.Delete(real, recursive: true);
        }
    }

    /// <summary>
    /// A state folder that is a link leading nowhere is refused, named, before anything would make the folder there:
    /// it isn't a folder, so a check that asked for one first would pass it by.
    /// </summary>
    [Test]
    public void AStateFolderThatIsALinkToNowhere_StopsTheStart_NamingIt()
    {
        string gone = Path.Combine(Path.GetTempPath(), $"state-gone-{Guid.NewGuid():N}");
        string linked = Path.Combine(Path.GetTempPath(), $"state-dangling-{Guid.NewGuid():N}");
        Directory.CreateDirectory(gone);

        try
        {
            Link(linked, gone);
            Directory.Delete(gone);

            Assert.That(() => StateFolderGuard.CheckNotALink(linked),
                Throws.InvalidOperationException.With.Message.Contains($"{linked} is itself a link"));
        }
        finally
        {
            // A junction is a folder to Windows; a symbolic link that leads nowhere is a file to Linux.
            if (OperatingSystem.IsWindows()) Directory.Delete(linked);
            else File.Delete(linked);
        }
    }

    /// <summary>
    /// The walk names an entry exactly when <c>IsLink</c> says it is one, a socket's file too: on Windows that is a
    /// reparse point .NET gives no target for, so a walk that asked for a target would pass it by.
    /// </summary>
    [Test]
    public void ASocketInIt_IsNamedExactlyWhenIsLinkSaysSo()
    {
        string path = Path.Combine(_state, "records", "s");
        // The socket stays open, since .NET removes the file it bound when the socket is let go.
        using var socket = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
        Outside.Tool(TryBind(socket, path), "This machine can't make a Unix socket's file there");
        var entry = new FileInfo(path);
        Assert.That(entry.Exists, Is.True, "the socket's file is there");
        bool isLink = StateFolderGuard.IsLink(entry);

        var check = () => StateFolderGuard.CheckNoLinks(_state);

        Assert.Multiple(() =>
        {
            if (OperatingSystem.IsWindows())
                Assert.That((isLink, entry.LinkTarget), Is.EqualTo((true, (string?)null)), "a point with no target");
            if (isLink) Assert.That(check, Throws.InvalidOperationException.With.Message.Contains(path));
            else Assert.That(check, Throws.Nothing);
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

    /// <summary>
    /// Binds the socket to its file, or says it can't: an older Windows has no Unix sockets, and a path past the
    /// system's length for one is refused.
    /// </summary>
    private static bool TryBind(Socket socket, string path)
    {
        try
        {
            socket.Bind(new UnixDomainSocketEndPoint(path));
            return true;
        }
        catch (Exception ex) when (ex is SocketException or ArgumentException or PlatformNotSupportedException)
        {
            return false;
        }
    }

    /// <summary>A folder link: a junction on Windows, which needs no rights, else a symbolic link.</summary>
    private static void Link(string link, string target) => FolderLink.Make(link, target);
}
