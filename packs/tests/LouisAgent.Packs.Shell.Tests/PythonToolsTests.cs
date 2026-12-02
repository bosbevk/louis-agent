using LouisAgent.Abstractions.Tools.Scripts;
using LouisAgent.Testing;
using LouisAgent.Packs.Shell;

namespace LouisAgent.Packs.Shell.Tests;

/// <summary>
/// The Python tools' checks before anything runs: a package named and nothing else, one program, inline or by its
/// path, and a path the workspace's.
/// </summary>
public class PythonToolsTests
{
    private string _root = null!;

    private string _venv = null!;

    private PythonTools _tools = null!;

    /// <summary>A fresh workspace, a virtual environment's place in it, and the tools working there.</summary>
    [SetUp]
    public void SetUp()
    {
        _root = Directory.CreateTempSubdirectory("python-tools-").FullName;
        _venv = Path.Combine(_root, ".venv-test");
        _tools = new PythonTools(_root, new ScriptInterpreters { PythonVenv = _venv });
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

    /// <summary>
    /// A package's name, with its extras and its version's constraints, is a requirement pip may install.
    /// </summary>
    [TestCase("requests")]
    [TestCase("pandas==2.2.2")]
    [TestCase("numpy>=2,<3")]
    [TestCase("uvicorn[standard]")]
    [TestCase("ruamel.yaml~=0.18")]
    public void RequirementSpec_AcceptsPackageSpecifiers(string spec) =>
        Assert.That(PythonTools.RequirementSpec().IsMatch(spec), Is.True);

    /// <summary>
    /// A pip option, a file, a path or an address is not a requirement, so pip never reads it as one.
    /// </summary>
    [TestCase("--index-url")]
    [TestCase("-r")]
    [TestCase("requests;rm")]
    [TestCase("../evil")]
    [TestCase("https://example.com/pkg.whl")]
    public void RequirementSpec_RejectsOptionsAndUrls(string spec) =>
        Assert.That(PythonTools.RequirementSpec().IsMatch(spec), Is.False);

    /// <summary>An install that slips an option in beside a package is refused whole.</summary>
    [Test]
    public void PythonInstallPackages_RejectsPipOptions()
    {
        Assert.That(_tools.PythonInstallPackages("requests --index-url http://evil"),
            Does.Contain("not a valid package specifier"));
    }

    /// <summary>Neither code nor a script, or both, is refused: the tool runs exactly one.</summary>
    [TestCase("", "")]
    [TestCase("print(1)", "script.py")]
    public void PythonRun_RequiresExactlyOneOfCodeOrScript(string code, string script)
    {
        Assert.That(_tools.PythonRun(code, script), Does.Contain("exactly one"));
    }

    /// <summary>A script above the workspace is refused before anything runs.</summary>
    [Test]
    public void PythonRun_RejectsPathsOutsideWorkspace() =>
        Assert.That(_tools.PythonRun(scriptPath: "../outside.py"), Does.Contain("inside the workspace"));

    /// <summary>A script's path is the workspace's, relative, as every file tool takes one, even inside it.</summary>
    [Test]
    public void PythonRun_RejectsAnAbsolutePath() =>
        Assert.That(_tools.PythonRun(scriptPath: Path.Combine(_root, "script.py")), Does.Contain("must be relative"));
}
