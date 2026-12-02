using LouisAgent.Abstractions.Tools.Scripts;
using LouisAgent.Testing;
using LouisAgent.Packs.Shell;

namespace LouisAgent.Packs.Shell.Tests;

/// <summary>
/// The PowerShell tool's checks before anything runs: one script, inline or by its path, a path the workspace's, and
/// a file that is a .ps1.
/// </summary>
public class PowerShellToolsTests
{
    private string _root = null!;

    private PowerShellTools _tools = null!;

    /// <summary>A fresh workspace and the tool working in it.</summary>
    [SetUp]
    public void SetUp()
    {
        _root = Directory.CreateTempSubdirectory("powershell-tools-").FullName;
        _tools = new PowerShellTools(_root, new ScriptInterpreters());
    }

    /// <summary>The workspace goes with the test.</summary>
    [TearDown]
    public void TearDown()
    {
        try
        {
            Directory.Delete(_root, recursive: true);
        }
        catch (IOException)
        {
            // A process the test started may still hold a file for a moment; the temp folder is cleared later.
        }
    }

    /// <summary>Neither a script nor a path, or both, is refused: the tool runs exactly one.</summary>
    [TestCase("", "")]
    [TestCase("'hi'", "script.ps1")]
    public void PowerShellRun_RequiresExactlyOneOfScriptOrPath(string script, string path) =>
        Assert.That(_tools.PowerShellRun(script, path), Does.Contain("exactly one"));

    /// <summary>A script above the workspace is refused before anything runs.</summary>
    [Test]
    public void PowerShellRun_RejectsPathsOutsideWorkspace() =>
        Assert.That(_tools.PowerShellRun(scriptPath: "../outside.ps1"), Does.Contain("inside the workspace"));

    /// <summary>A script's path is the workspace's, relative, as every file tool takes one, even inside it.</summary>
    [Test]
    public void PowerShellRun_RejectsAnAbsolutePath() =>
        Assert.That(_tools.PowerShellRun(scriptPath: Path.Combine(_root, "script.ps1")),
            Does.Contain("must be relative"));

    /// <summary>A file that isn't a PowerShell script is refused, so the tool never runs another kind.</summary>
    [Test]
    public void PowerShellRun_RejectsNonPs1Files()
    {
        File.WriteAllText(Path.Combine(_root, "notes.txt"), "x");
        Assert.That(_tools.PowerShellRun(scriptPath: "notes.txt"), Does.Contain(".ps1"));
    }
}
