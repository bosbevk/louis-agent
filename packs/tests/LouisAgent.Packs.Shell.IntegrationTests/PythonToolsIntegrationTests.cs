using LouisAgent.Abstractions.Tools.Scripts;
using LouisAgent.Testing;
using LouisAgent.Packs.Shell;

namespace LouisAgent.Packs.Shell.IntegrationTests;

[Category("Integration")]
public class PythonToolsIntegrationTests
{
    private string _root = null!;

    private string _venv = null!;

    private PythonTools _tools = null!;

    [SetUp]
    public void SetUp()
    {
        _root = Directory.CreateTempSubdirectory("python-tools-").FullName;
        _venv = Path.Combine(_root, ".venv-test");
        _tools = new PythonTools(_root, new ScriptInterpreters { PythonVenv = _venv });
    }

    [TearDown]
    public void TearDown()
    {
        try
        {
            Directory.Delete(_root, recursive: true);
        }
        catch (IOException)
        {
        }
    }

    [Test]
    public void PythonRun_InlineCode_ReturnsOutputArgsAndStdin()
    {
        RequirePython();

        var result = _tools.PythonRun(
            code: "import sys\nprint('hello', sys.argv[1], sys.stdin.read().strip())",
            arguments: "\"big world\"",
            standardInput: "from stdin");

        Assert.That(result, Does.Contain("Exit code: 0"));
        Assert.That(result, Does.Contain("hello big world from stdin"));
    }

    [Test]
    public void PythonRun_ReportsTracebackWithSnippetName()
    {
        RequirePython();

        var result = _tools.PythonRun(code: "def f():\n    raise ValueError('boom')\nf()");

        Assert.That(result, Does.Contain("Exit code: 1"));
        Assert.That(result, Does.Contain("ValueError: boom"));
        Assert.That(result, Does.Contain("<snippet>"));
        Assert.That(result, Does.Not.Contain("snippet_"), "temp file path should be hidden");
    }

    [Test]
    public void PythonRun_ScriptPath_RunsFromWorkspaceRoot()
    {
        RequirePython();
        Directory.CreateDirectory(Path.Combine(_root, "scripts"));
        File.WriteAllText(Path.Combine(_root, "data.txt"), "42");
        File.WriteAllText(Path.Combine(_root, "scripts", "read.py"), "print(open('data.txt').read())");

        Assert.That(_tools.PythonRun(scriptPath: "scripts/read.py"), Does.Contain("42"));
    }

    [Test]
    public void PythonRun_KillsProgramAfterTimeout()
    {
        RequirePython();

        var result = _tools.PythonRun(code: "import time\nwhile True: time.sleep(1)", timeoutSeconds: 2);

        Assert.That(result, Does.Contain("was killed"));
    }

    [Test]
    [Explicit("Creates a virtual environment and downloads a package from PyPI")]
    public void PythonInstallPackages_InstallsIntoVenvAndRunUsesIt()
    {
        RequirePython();

        Assert.That(_tools.PythonInstallPackages("six"), Does.Not.Contain("FAILED"));
        Assert.That(_tools.PythonRun(code: "import six, sys\nprint(sys.prefix)"), Does.Contain(".venv-test"));
    }

    private void RequirePython() =>
        Outside.Tool(new PythonRunner(Path.GetTempPath(), new ScriptInterpreters()).ResolveInterpreter() is not null,
            "Python 3 is not installed on this machine");
}
