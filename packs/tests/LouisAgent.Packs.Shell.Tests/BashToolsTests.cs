using LouisAgent.Abstractions.Tools.Scripts;
using LouisAgent.Testing;
using LouisAgent.Packs.Shell;

namespace LouisAgent.Packs.Shell.Tests;

/// <summary>
/// The bash tool's checks before anything runs: one script, inline or by its path, and a path the workspace's.
/// </summary>
public class BashToolsTests
{
    private string _root = null!;

    private BashTools _tools = null!;

    /// <summary>A fresh workspace and the tool working in it.</summary>
    [SetUp]
    public void SetUp()
    {
        _root = Directory.CreateTempSubdirectory("bash-tools-").FullName;
        _tools = new BashTools(_root, new ScriptInterpreters());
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
    [TestCase("echo hi", "script.sh")]
    public void BashRun_RequiresExactlyOneOfScriptOrPath(string script, string path) =>
        Assert.That(_tools.BashRun(script, path), Does.Contain("exactly one"));

    /// <summary>A script above the workspace is refused before anything runs.</summary>
    [Test]
    public void BashRun_RejectsPathsOutsideWorkspace() =>
        Assert.That(_tools.BashRun(scriptPath: "../outside.sh"), Does.Contain("inside the workspace"));

    /// <summary>A script's path is the workspace's, relative, as every file tool takes one, even inside it.</summary>
    [Test]
    public void BashRun_RejectsAnAbsolutePath() =>
        Assert.That(_tools.BashRun(scriptPath: Path.Combine(_root, "script.sh")), Does.Contain("must be relative"));
}
