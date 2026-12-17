using System.Net;
using System.Net.Sockets;
using LouisAgent.Abstractions.Tools;
using LouisAgent.Abstractions.Tools.Scripts;
using LouisAgent.Core.Audit.Records;
using LouisAgent.Testing.Audit;
using LouisAgent.Testing.Stopping;
using Microsoft.Extensions.AI;

namespace LouisAgent.Packs.Shell.IntegrationTests.Stopping;

/// <summary>
/// Stopping a script's call stops the script and everything it started, and the audit says its outcome is unknown.
/// </summary>
[Category("Integration")]
public class StoppedCallTests
{
    /// <summary>Longer than any test waits, so a script that ends was stopped.</summary>
    private const int LongRun = 30;

    /// <summary>How long pip may take to start and ask the package index.</summary>
    private static readonly TimeSpan InstallStartLimit = TimeSpan.FromMinutes(1);

    private string _root = null!;
    private TickFile _ticks = null!;

    /// <summary>A workspace of the test's own.</summary>
    [SetUp]
    public void SetUp()
    {
        _root = Directory.CreateTempSubdirectory("stopped-call-").FullName;
        _ticks = new TickFile(_root);
    }

    /// <summary>Clears the workspace, unless a program that wasn't stopped still holds it.</summary>
    [TearDown]
    public void TearDown()
    {
        try
        {
            Directory.Delete(_root, recursive: true);
        }
        catch (Exception held) when (held is IOException or UnauthorizedAccessException)
        {
        }
    }

    /// <summary>A bash script stops with its call.</summary>
    [Test]
    public async Task ABashScript_StopsWithItsCall()
    {
        var script = new AIFunctionArguments { ["script"] = TickFile.BashLoop(LongRun) };

        await AssertTheProgramStops(Bash(), script);
    }

    /// <summary>A program the script started stops with it.</summary>
    [Test]
    public async Task AProgramTheScriptStarted_StopsWithItsCall()
    {
        var script = new AIFunctionArguments { ["script"] = $"bash -c '{TickFile.BashLoop(LongRun)}'; echo done" };

        await AssertTheProgramStops(Bash(), script);
    }

    /// <summary>A program left running by one that has already ended stops with the script that began it.</summary>
    [Test]
    public async Task AProgramWhoseParentHasEnded_StopsWithItsCall()
    {
        var script = new AIFunctionArguments
        {
            ["script"] = $"(({TickFile.BashLoop(LongRun)}) > /dev/null 2>&1 &); sleep {LongRun}"
        };

        await AssertTheProgramStops(Bash(), script);
    }

    /// <summary>A PowerShell script stops with its call.</summary>
    [Test]
    public async Task APowerShellScript_StopsWithItsCall()
    {
        var tools = new PowerShellTools(_root, new ScriptInterpreters());
        var script = new AIFunctionArguments { ["script"] = TickFile.PowerShellLoop(LongRun) };
        Outside.Tool(new PowerShellRunner(_root, new ScriptInterpreters()).ResolveInterpreter() is not null,
            "PowerShell is not installed");

        await AssertTheProgramStops(StartedCall.FunctionOf(tools, nameof(PowerShellTools.PowerShellRun)), script);
    }

    /// <summary>A Python program stops with its call.</summary>
    [Test]
    public async Task APythonProgram_StopsWithItsCall()
    {
        RequirePython();
        var code = new AIFunctionArguments { ["code"] = TickFile.PythonLoop(LongRun) };

        await AssertTheProgramStops(Python(nameof(PythonTools.PythonRun), new ScriptInterpreters()), code);
    }

    /// <summary>An install stops with its call, while pip waits for a package index that never answers.</summary>
    [Test]
    public async Task AnInstall_StopsWithItsCall()
    {
        RequirePython();
        using var silentIndex = new TcpListener(IPAddress.Loopback, 0);
        silentIndex.Start();
        var interpreters = new ScriptInterpreters { PythonVenv = Path.Combine(_root, "venv") };
        MakeVirtualEnvironment(interpreters, $"http://{silentIndex.LocalEndpoint}/simple");
        var packages = new AIFunctionArguments { ["packages"] = "six" };

        using var call = new StartedCall(Python(nameof(PythonTools.PythonInstallPackages), interpreters), packages);
        using var asked = await call.WaitWhileRunningAsync(late => silentIndex.AcceptSocketAsync(late).AsTask(),
            InstallStartLimit);

        await call.AssertStopsAsync();
    }

    /// <summary>A stopped script may have changed something first, so its outcome is unknown.</summary>
    [Test]
    public async Task AStoppedScript_IsAuditedAsUnknown()
    {
        var sink = new InMemoryAuditSink();
        var script = new AIFunctionArguments { ["script"] = TickFile.BashLoop(LongRun) };

        await AssertTheProgramStops(StartedCall.Audited(Bash(), sink), script);

        Assert.That(sink.Records.Select(record => record.Outcome),
            Is.EqualTo(new AuditOutcome?[] { null, AuditOutcome.Unknown }));
    }

    /// <summary>
    /// A script killed at its time limit may have changed something first, so its outcome is unknown, while the model
    /// still reads that it was killed.
    /// </summary>
    [Test]
    public async Task AScriptPastItsLimit_IsAuditedAsUnknown()
    {
        var sink = new InMemoryAuditSink();
        var script = new AIFunctionArguments
        {
            ["script"] = TickFile.BashLoop(LongRun),
            ["timeoutSeconds"] = 1
        };

        using var call = new StartedCall(StartedCall.Audited(Bash(), sink), script);
        string answer = await call.AnswerInTimeAsync();

        Assert.That(answer, Does.Contain("Script was still running after 1s and was killed."));
        Assert.That(sink.Records.Select(record => record.Outcome),
            Is.EqualTo(new AuditOutcome?[] { null, AuditOutcome.Unknown }));
    }

    /// <summary>
    /// Making the virtual environment is the install's own work, so one cut off half way leaves the call unknown.
    /// </summary>
    [Test]
    public async Task AnEnvironmentCutOffWhileItIsMade_IsAuditedAsUnknown()
    {
        // A Python that says its version and never finishes anything else.
        string python = ProgramFile.Write(_root,
            batch:
            [
                "if \"%~1\"==\"--version\" goto version",
                "ping -n 60 127.0.0.1 > nul",
                "exit /b 0",
                ":version",
                "echo Python 3.14.0",
                "exit /b 0"
            ],
            shell: ["[ \"$1\" = --version ] || exec sleep 60", "echo Python 3.14.0"]);
        var named = new ScriptInterpreters
        {
            PythonPath = python,
            PythonVenv = Path.Combine(_root, "venv")
        };
        var tools = new PythonTools(_root, named) { EnvironmentLimit = TimeSpan.FromSeconds(1) };
        var sink = new InMemoryAuditSink();
        AIFunction install = StartedCall.FunctionOf(tools, nameof(PythonTools.PythonInstallPackages));
        var packages = new AIFunctionArguments { ["packages"] = "six" };

        using var call = new StartedCall(StartedCall.Audited(install, sink), packages);
        string answer = await call.AnswerInTimeAsync();

        Assert.That(answer, Does.Contain("virtual environment"));
        Assert.That(sink.Records.Select(record => record.Outcome),
            Is.EqualTo(new AuditOutcome?[] { null, AuditOutcome.Unknown }));
    }

    /// <summary>A call stopped before it ran starts no script.</summary>
    [Test]
    public void ACallAlreadyStopped_StartsNoScript()
    {
        var script = new AIFunctionArguments { ["script"] = "touch started" };

        Assert.That(async () => await Bash().InvokeAsync(script, new CancellationToken(canceled: true)),
            Throws.InstanceOf<OperationCanceledException>());
        Assert.That(File.Exists(Path.Combine(_root, "started")), Is.False);
    }

    /// <summary>A call stopped before it ran makes no virtual environment for its install.</summary>
    [Test]
    public void AnInstallAlreadyStopped_MakesNoVirtualEnvironment()
    {
        RequirePython();
        string venv = Path.Combine(_root, "venv");
        var install = Python(nameof(PythonTools.PythonInstallPackages), new ScriptInterpreters { PythonVenv = venv });
        var packages = new AIFunctionArguments { ["packages"] = "six" };

        Assert.That(async () => await install.InvokeAsync(packages, new CancellationToken(canceled: true)),
            Throws.InstanceOf<OperationCanceledException>());
        Assert.That(Directory.Exists(venv), Is.False);
    }

    /// <summary>A call stopped before it ran doesn't start an interpreter either, to ask for its version.</summary>
    [TestCase(nameof(PowerShellTools.PowerShellRun), "script")]
    [TestCase(nameof(PythonTools.PythonRun), "code")]
    public void ACallAlreadyStopped_StartsNoInterpreter(string tool, string parameter)
    {
        // An interpreter that only leaves a file where it was started.
        string interpreter = ProgramFile.Write(_root, batch: ["echo started> started"], shell: ["touch started"]);
        var named = new ScriptInterpreters
        {
            PowerShellPath = interpreter,
            PythonPath = interpreter,
            PythonVenv = Path.Combine(_root, "venv")
        };
        object tools = tool == nameof(PythonTools.PythonRun)
            ? new PythonTools(_root, named)
            : new PowerShellTools(_root, named);
        AIFunction function = StartedCall.FunctionOf(tools, tool);
        var script = new AIFunctionArguments { [parameter] = "1" };

        Assert.That(async () => await function.InvokeAsync(script, new CancellationToken(canceled: true)),
            Throws.InstanceOf<OperationCanceledException>());
        Assert.That(File.Exists(Path.Combine(_root, "started")), Is.False);
    }

    /// <summary>A script that ends by itself leaves what it detached running, as a build leaves its server.</summary>
    [Test]
    public async Task AScriptThatEnds_LeavesWhatItDetachedRunning()
    {
        var script = new AIFunctionArguments
        {
            ["script"] = $"({TickFile.BashLoop(times: 8)}) < /dev/null > /dev/null 2>&1 & echo detached"
        };

        using var call = new StartedCall(Bash(), script);
        string answer = await call.AnswerInTimeAsync();
        await _ticks.WaitForFirstTickAsync();

        Assert.That(answer, Does.Contain("Exit code: 0").And.Contain("detached"));
        Assert.That(await _ticks.IsGrowingAsync(), Is.True, "the detached program was stopped");
    }

    /// <summary>Starts the call, stops it once its program ticks, and checks that it ticks no more.</summary>
    private async Task AssertTheProgramStops(AIFunction function, AIFunctionArguments arguments)
    {
        using var call = new StartedCall(function, arguments);
        await _ticks.WaitForFirstTickAsync();

        await call.AssertStopsAsync();

        Assert.That(await _ticks.IsGrowingAsync(), Is.False, "the program still runs");
    }

    /// <summary>The bash tool over the workspace.</summary>
    private AIFunction Bash()
    {
        Outside.Tool(BashRunner.FindBash(null) is not null, "bash is not installed");
        return StartedCall.FunctionOf(new BashTools(_root, new ScriptInterpreters()), nameof(BashTools.BashRun));
    }

    /// <summary>A Python tool over the workspace, with these interpreters.</summary>
    private AIFunction Python(string tool, ScriptInterpreters interpreters) =>
        StartedCall.FunctionOf(new PythonTools(_root, interpreters), tool);

    /// <summary>Makes the agent's virtual environment, its pip asking only the index at this address.</summary>
    private void MakeVirtualEnvironment(ScriptInterpreters interpreters, string index)
    {
        var python = new PythonRunner(_root, interpreters).ResolveInterpreter()!;
        var made = ProcessRunner.Run(python.FileName, [.. python.PrefixArgs, "-m", "venv", interpreters.PythonVenv!],
            _root, TimeSpan.FromMinutes(2), ChildAccount.Host);
        Outside.Tool(made.ExitCode == 0, $"Python makes no virtual environment here: {made.Output}");

        string settings = OperatingSystem.IsWindows() ? "pip.ini" : "pip.conf";
        File.WriteAllText(Path.Combine(interpreters.PythonVenv!, settings), $"[global]\nindex-url = {index}\n");
    }

    /// <summary>Skips the test where there is no Python, and fails it where there must be one.</summary>
    private void RequirePython() =>
        Outside.Tool(new PythonRunner(_root, new ScriptInterpreters()).ResolveInterpreter() is not null,
            "Python 3 is not installed");
}
