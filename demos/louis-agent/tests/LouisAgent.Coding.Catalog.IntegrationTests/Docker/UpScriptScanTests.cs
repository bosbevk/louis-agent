using System.Runtime.Versioning;
using LouisAgent.Testing;
using LouisAgent.Testing.Secrets;

namespace LouisAgent.Coding.Catalog.IntegrationTests.Docker;

/// <summary>
/// The coding stack's up.ps1 looks for a secret wherever the agent's containers could reach one: through a link, in
/// a folder it can't read, and in a file git holds. What it can't see stops it; only a template passes.
/// </summary>
[Category("Integration")]
public class UpScriptScanTests
{
    private const string Script = "demos/louis-agent/docker/up.ps1";

    private const string Module = "src/tools/StackSecrets";

    private const string EnvFile = "demos/louis-agent/config/.env";

    /// <summary>What the stand-in docker ends with, so a run that reached compose is seen.</summary>
    private const int ComposesExit = 7;

    /// <summary>This test's clone, made fresh and removed after.</summary>
    private StackClone _clone = null!;

    /// <summary>A fresh clone with a safe folder, and a stand-in docker.</summary>
    [SetUp]
    public void SetUp()
    {
        _clone = StackClone.Create(Script, Module);
        string folder = Path.Combine(_clone.Elsewhere, "secrets");
        _clone.WriteLines(EnvFile, $"SECRETS_FOLDER={folder}", $"REPOSITORIES_PATH={_clone.Repositories}");
        _clone.FakeDocker(ComposesExit);
    }

    /// <summary>Removes the clone.</summary>
    [TearDown]
    public void TearDown() => _clone.Dispose();

    /// <summary>
    /// A file link under the repositories that is named like a secret, or leads to a file that is, is named and
    /// stops a start, what it leads to never read.
    /// </summary>
    [TestCase("other/.env")]
    [TestCase("other/notes.txt")]
    public void AFileLinkToASecret_IsNamed_AndStopsAStart(string under)
    {
        string kept = Path.Combine(_clone.Elsewhere, "kept", "secrets.env");
        Directory.CreateDirectory(Path.GetDirectoryName(kept)!);
        File.WriteAllText(kept, "KEY=planted-value\n");
        string link = Path.Combine(_clone.Repositories, under);
        Directory.CreateDirectory(Path.GetDirectoryName(link)!);
        LinkFile(link, kept);

        var run = _clone.RunScript(Script, "up", "-d");

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Not.Zero);
            Assert.That(run.Said, Does.Contain(link).And.Not.Contain("planted-value"));
            Assert.That(_clone.DockerArgs, Is.Empty, "compose never ran");
        });
    }

    /// <summary>
    /// A file link that leads out of what is scanned is named whatever its target is called, and stops a start but
    /// not a teardown, since the scan never sees the file behind it.
    /// </summary>
    [Test]
    public void AFileLinkOutOfTheScan_StopsAStart_ButNotADown()
    {
        string outside = Path.Combine(_clone.Elsewhere, "kept", "notes.txt");
        Directory.CreateDirectory(Path.GetDirectoryName(outside)!);
        File.WriteAllText(outside, "nothing\n");
        string link = Path.Combine(_clone.Repositories, "other", "notes.txt");
        Directory.CreateDirectory(Path.GetDirectoryName(link)!);
        LinkFile(link, outside);

        var start = _clone.RunScript(Script, "up", "-d");
        var down = _clone.RunScript(Script, "down");

        Assert.Multiple(() =>
        {
            Assert.That(start.ExitCode, Is.Not.Zero.And.Not.EqualTo(ComposesExit));
            Assert.That(start.Said, Does.Contain(link).And.Contain("isn't scanned"));
            Assert.That(down.ExitCode, Is.EqualTo(ComposesExit), down.Error);
        });
    }

    /// <summary>
    /// A folder link that leads out of what is scanned is named and stops a start, since nothing behind it was
    /// looked at.
    /// </summary>
    [Test]
    public void AFolderLinkOutOfTheScan_IsNamed_AndStopsAStart()
    {
        string vault = Path.Combine(_clone.Elsewhere, "vault");
        Directory.CreateDirectory(vault);
        File.WriteAllText(Path.Combine(vault, "secrets.env"), "KEY=planted-value\n");
        string link = Path.Combine(_clone.Repositories, "vault");
        _clone.MakeLink(link, vault);

        var run = _clone.RunScript(Script, "up", "-d");

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Not.Zero);
            Assert.That(run.Said, Does.Contain(link).And.Not.Contain("planted-value"));
            Assert.That(_clone.DockerArgs, Is.Empty, "compose never ran");
        });
    }

    /// <summary>
    /// A folder link to a folder the scan reaches anyway lets a start through, since that folder is looked at.
    /// </summary>
    [Test]
    public void AFolderLinkInsideTheScan_LetsAStartThrough()
    {
        string plain = Path.Combine(_clone.Repositories, "plain");
        Directory.CreateDirectory(plain);
        File.WriteAllText(Path.Combine(plain, "readme.md"), "nothing kept\n");
        _clone.MakeLink(Path.Combine(_clone.Repositories, "alias"), plain);

        var run = _clone.RunScript(Script, "up", "-d");

        Assert.That(run.ExitCode, Is.EqualTo(ComposesExit), run.Error);
    }

    /// <summary>A file git holds, named like a secret and no template, is named and stops a start.</summary>
    [TestCase("config/.env")]
    [TestCase("server.pem")]
    [TestCase("secrets.env")]
    public void ATrackedSecret_IsNamed_AndStopsAStart(string inOther)
    {
        string file = _clone.Plant($"other/{inOther}");
        _clone.Run("git", ["-C", Path.Combine(_clone.Repositories, "other"), "add", inOther]);

        var run = _clone.RunScript(Script, "up", "-d");

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Not.Zero);
            Assert.That(run.Said, Does.Contain(file).And.Not.Contain("planted-value"));
            Assert.That(_clone.DockerArgs, Is.Empty, "compose never ran");
        });
    }

    /// <summary>
    /// A secret found in this clone, the images' build context, stops a build too, whatever its name's case, since
    /// Docker's ignore rules match case exactly; one found only in another repository never reaches a build, so a
    /// build still runs.
    /// </summary>
    [TestCase("clone/demos/x/.ENV", false)]
    [TestCase("clone/tls/server.KEY", false)]
    [TestCase("clone/demos/x/.env.local", false)]
    [TestCase("other/.ENV", true)]
    public void ABuild_RunsOnlyWhileNothingFoundLiesInTheClone(string under, bool builds)
    {
        string file = _clone.Plant(under);

        var run = _clone.RunScript(Script, "build");

        Assert.Multiple(() =>
        {
            Assert.That(run.Said, Does.Contain(file));
            Assert.That(run.ExitCode, builds ? Is.EqualTo(ComposesExit) : Is.Not.Zero, run.Error);
            Assert.That(_clone.DockerArgs, builds ? Is.Not.Empty : Is.Empty, "whether compose ran");
        });
    }

    /// <summary>
    /// A clone started through a folder link is checked as the folder it really is: its own .env is still its own,
    /// and a secret found in it still stops a build.
    /// </summary>
    [Test]
    public void ACloneReachedThroughALink_IsCheckedAsItReallyIs()
    {
        string through = Path.Combine(_clone.Elsewhere, "through");
        _clone.MakeLink(through, _clone.Clone);
        string[] script = ["-NoProfile", "-NonInteractive", "-File", Path.Combine(through, Script)];

        var start = _clone.Run("pwsh", [.. script, "up", "-d"]);
        string file = _clone.Plant("clone/demos/x/.ENV");
        var build = _clone.Run("pwsh", [.. script, "build"]);

        Assert.Multiple(() =>
        {
            Assert.That(start.ExitCode, Is.EqualTo(ComposesExit), start.Error);
            Assert.That(build.ExitCode, Is.Not.Zero, "the build is refused");
            Assert.That(build.Said, Does.Contain(".ENV"));
        });
    }

    /// <summary>
    /// The sites' .env in another case is no stack's own, whatever it holds, since only the name the build leaves
    /// out is.
    /// </summary>
    [Test]
    public void TheSitesEnvInAnotherCase_StopsABuild()
    {
        string file = _clone.Plant("clone/src/site/config/.ENV");
        File.WriteAllText(file, "SITE_SECRETS_FOLDER=/elsewhere/site-secrets\n");

        var run = _clone.RunScript(Script, "build");

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Not.Zero, run.Error);
            Assert.That(_clone.DockerArgs, Is.Empty, "compose never ran");
        });
    }

    /// <summary>
    /// A folder the scan can't read is named and stops a start, since what lies in it is unknown, but a teardown
    /// still runs, so a folder closed from inside a container can't keep the stack up.
    /// </summary>
    [Test]
    [UnsupportedOSPlatform("windows")]
    public void AFolderTheScanCantRead_StopsAStart_ButNotADown()
    {
        Outside.Tool(!OperatingSystem.IsWindows(), "A folder no one may read is made with a Unix mode");
        Outside.Tool(Environment.UserName != "root", "root reads every folder, so none is closed to it");
        string closed = Path.Combine(_clone.Repositories, "closed");
        Directory.CreateDirectory(closed);
        File.SetUnixFileMode(closed, UnixFileMode.None);

        try
        {
            var start = _clone.RunScript(Script, "up", "-d");
            var down = _clone.RunScript(Script, "down");

            Assert.Multiple(() =>
            {
                Assert.That(start.ExitCode, Is.Not.Zero.And.Not.EqualTo(ComposesExit));
                Assert.That(start.Said, Does.Contain(closed).And.Contain("can't be read"));
                Assert.That(down.ExitCode, Is.EqualTo(ComposesExit), down.Error);
            });
        }
        finally
        {
            File.SetUnixFileMode(closed, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }
    }

    /// <summary>Makes a file link, or skips the test where this machine can't.</summary>
    private static void LinkFile(string link, string target)
    {
        bool made;
        try
        {
            File.CreateSymbolicLink(link, target);
            made = true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            made = false;
        }

        Outside.Tool(made, "This machine can't make a symbolic link (Windows needs Developer Mode for one)");
    }
}
