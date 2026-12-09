using LouisAgent.Testing;
using LouisAgent.Testing.Secrets;

namespace LouisAgent.Coding.Catalog.IntegrationTests.Docker;

/// <summary>
/// No file this repository tracks is one the stacks' doors name as a secret, so a name that only looks like one fails
/// here, in CI, and never first at a stack's start.
/// </summary>
[Category("Integration")]
public class TrackedFilesTests
{
    // The scan's own name check, from its own file, over git's own list read whole with -z, since git quotes a path
    // with an unusual character otherwise; the paths come in through the environment, never inside the command.
    private const string Command =
        """
        Import-Module $env:SCAN_MODULE -Force
        (git -C $env:LISTED_ROOT ls-files -z) -split "`0" |
            Where-Object { $_ -and (Test-SecretName (Split-Path $_ -Leaf)) }
        """;

    /// <summary>The scan's module in this repository.</summary>
    private static string ScanModule =>
        Path.Combine(TestPaths.RepoRoot, "src", "tools", "StackSecrets", "StrayScan.psm1");

    /// <summary>A clone to run in, made fresh and removed after.</summary>
    private StackClone _clone = null!;

    /// <summary>A fresh clone, so the run gets a home of its own and the shared runner.</summary>
    [SetUp]
    public void SetUp() => _clone = StackClone.Create();

    /// <summary>Removes the clone.</summary>
    [TearDown]
    public void TearDown() => _clone.Dispose();

    /// <summary>Not one file this repository tracks is named by the doors.</summary>
    [Test]
    public void NoTrackedFile_IsOneTheDoorsName()
    {
        string[] named = Named(TestPaths.RepoRoot);

        Assert.That(named, Is.Empty, "a tracked file the doors would refuse a start beside");
    }

    /// <summary>
    /// A tracked secret under a folder with an accented name is still named, since git's list is read whole.
    /// </summary>
    [Test]
    public void ATrackedSecretUnderAnAccentedFolder_IsNamed()
    {
        string secret = _clone.InClone(Path.Combine("données", ".env"));
        Directory.CreateDirectory(Path.GetDirectoryName(secret)!);
        File.WriteAllText(secret, "KEY=value\n");
        _clone.Run("git", ["-C", _clone.Clone, "add", "-A"]);

        string[] named = Named(_clone.Clone);

        Assert.That(named, Has.Length.EqualTo(1).And.All.EndsWith("/.env"));
    }

    /// <summary>The files git tracks under that root which the doors name, one path each.</summary>
    private string[] Named(string root)
    {
        _clone.Inherited["SCAN_MODULE"] = ScanModule;
        _clone.Inherited["LISTED_ROOT"] = root;

        ScriptRun run = _clone.Run("pwsh", ["-NoProfile", "-NonInteractive", "-Command", Command]);

        Assert.That((run.ExitCode, run.Said), Is.EqualTo((0, "")), "the scan ran");
        return run.Output.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
    }
}
