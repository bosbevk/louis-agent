using LouisAgent.Abstractions.Tools;
using LouisAgent.Abstractions.Tools.Scripts;
using LouisAgent.Core.Audit.Records;
using LouisAgent.Core.Prompting.Languages;
using LouisAgent.Testing.Audit;
using LouisAgent.Testing.Stopping;
using Microsoft.Extensions.AI;

namespace LouisAgent.Core.IntegrationTests.Abstractions.Tools.Scripts;

/// <summary>
/// Finding the interpreter comes before a script's call does its work, so a look-up that is cut off says nothing of
/// the call, and one for Python never installs it.
/// </summary>
[Category("Integration")]
public class InterpreterLookUpTests
{
    /// <summary>How long an interpreter that never answers is asked, and enough for a real one.</summary>
    private static readonly TimeSpan LookUpLimit = TimeSpan.FromSeconds(5);

    /// <summary>More than a script that only prints a word needs.</summary>
    private static readonly TimeSpan Enough = TimeSpan.FromMinutes(1);

    /// <summary>Less than a script that runs on needs.</summary>
    private static readonly TimeSpan TooShort = TimeSpan.FromSeconds(3);

    /// <summary>How many seconds a script that runs on would take.</summary>
    private const int LongRun = 30;

    /// <summary>The file an interpreter leaves when it is asked its version.</summary>
    private const string Asked = "asked.txt";

    /// <summary>The file an interpreter leaves when it is given a script.</summary>
    private const string Ran = "ran.txt";

    private string _root = null!;
    private InMemoryAuditSink _sink = null!;

    /// <summary>A workspace of the test's own, and an empty record.</summary>
    [SetUp]
    public void SetUp()
    {
        _root = Directory.CreateTempSubdirectory("look-up-").FullName;
        _sink = new InMemoryAuditSink();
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

    /// <summary>
    /// The host's interpreter never answers and is cut off, the machine's own runs the script to its end, and the call
    /// ran.
    /// </summary>
    [TestCase(ScriptLanguage.Python, "print('done')")]
    [TestCase(ScriptLanguage.PowerShell, "'done'")]
    public async Task ALookUpCutOff_IsNotTheCallsOutcome(ScriptLanguage language, string script)
    {
        RequireInterpreter(language);

        string printed = await RunAuditedAsync(language, script, Enough);

        Assert.That(printed, Does.Contain("done"));
        Assert.That(File.Exists(Path.Combine(_root, Asked)), Is.True, "the host's interpreter was never asked");
        Assert.That(Outcomes, Is.EqualTo(new AuditOutcome?[] { null, AuditOutcome.Ran }));
    }

    /// <summary>After the same look-up, a script cut off at its own limit leaves the call unknown.</summary>
    [TestCase(ScriptLanguage.Python)]
    [TestCase(ScriptLanguage.PowerShell)]
    public async Task AScriptCutOffAfterTheLookUp_IsUnknown(ScriptLanguage language)
    {
        RequireInterpreter(language);
        string script = language == ScriptLanguage.Python
            ? TickFile.PythonLoop(LongRun)
            : TickFile.PowerShellLoop(LongRun);

        await RunAuditedAsync(language, script, TooShort);

        Assert.That(Outcomes, Is.EqualTo(new AuditOutcome?[] { null, AuditOutcome.Unknown }));
    }

    /// <summary>
    /// Asking Python's version tells the Windows install manager to install nothing, and a script isn't told.
    /// </summary>
    [Test]
    public void OnlyTheLookUp_TurnsTheAutomaticInstallOff()
    {
        // It keeps what it was told of the install manager, a file for each way it was started.
        string python = ProgramFile.Write(_root,
            batch:
            [
                "if \"%~1\"==\"--version\" goto version",
                $"set PYTHON_MANAGER > {Ran} 2> nul",
                "exit /b 0",
                ":version",
                $"set PYTHON_MANAGER > {Asked} 2> nul",
                "echo Python 3.14.0",
                "exit /b 0"
            ],
            shell:
            [
                $"[ \"$1\" = --version ] || {{ env | grep PYTHON_MANAGER > {Ran}; exit 0; }}",
                $"env | grep PYTHON_MANAGER > {Asked}",
                "echo Python 3.14.0"
            ]);

        Python(python).RunScript("1", null, [], null, Enough, out _);

        Assert.Multiple(() =>
        {
            Assert.That(Kept(Asked), Is.EqualTo("PYTHON_MANAGER_AUTOMATIC_INSTALL=false"));
            Assert.That(Kept(Ran), Is.Empty);
        });
    }

    /// <summary>What an interpreter left in this file.</summary>
    private string Kept(string file) => File.ReadAllText(Path.Combine(_root, file)).Trim();

    /// <summary>
    /// Runs the script through a tool's call, audited, with a host's interpreter that never answers before the
    /// machine's own.
    /// </summary>
    private async Task<string> RunAuditedAsync(ScriptLanguage language, string script, TimeSpan limit)
    {
        string silent = ProgramFile.Write(_root,
            batch: [$"echo asked > {Asked}", "ping -n 60 127.0.0.1 > nul"],
            shell: [$"echo asked > {Asked}", "exec sleep 60"]);
        AIFunction call = AIFunctionFactory.Create(() => Run(language, silent, script, limit).Output);

        return $"{await StartedCall.Audited(call, _sink).InvokeAsync()}";
    }

    /// <summary>Runs the script in its language, asking this interpreter first.</summary>
    private ProcessRunner.Result Run(ScriptLanguage language, string interpreter, string script, TimeSpan limit) =>
        language switch
        {
            ScriptLanguage.Python => Python(interpreter).RunScript(script, null, [], null, limit, out _)!,
            ScriptLanguage.PowerShell => PowerShell(interpreter).RunScript(script, null, [], null, limit, out _)!,
            _ => throw new ArgumentOutOfRangeException(nameof(language), language, null)
        };

    /// <summary>The Python runner, asking this interpreter first, and with no virtual environment made yet.</summary>
    private PythonRunner Python(string? interpreter)
    {
        var interpreters = new ScriptInterpreters
        {
            PythonPath = interpreter,
            PythonVenv = Path.Combine(_root, "venv")
        };
        return new PythonRunner(_root, interpreters) { LookUpLimit = LookUpLimit };
    }

    /// <summary>The PowerShell runner, asking this interpreter first.</summary>
    private PowerShellRunner PowerShell(string? interpreter)
    {
        var interpreters = new ScriptInterpreters { PowerShellPath = interpreter };
        return new PowerShellRunner(_root, interpreters) { LookUpLimit = LookUpLimit };
    }

    /// <summary>
    /// Skips the test where the machine has no interpreter for the language. Asking it once here also means it starts
    /// quickly when the test asks again.
    /// </summary>
    private void RequireInterpreter(ScriptLanguage language)
    {
        bool isThere = language == ScriptLanguage.Python
            ? Python(null).ResolveInterpreter() is not null
            : PowerShell(null).ResolveInterpreter() is not null;
        Outside.Tool(isThere, $"{language} is not installed");
    }

    /// <summary>What the record says of the call, at its start and its end.</summary>
    private IEnumerable<AuditOutcome?> Outcomes => _sink.Records.Select(record => record.Outcome);
}
