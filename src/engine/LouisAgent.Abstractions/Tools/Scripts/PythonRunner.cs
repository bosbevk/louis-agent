using System.Text;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Abstractions.Tools.Outcomes;
using LouisAgent.Abstractions.Tools.Scripts.Messages;

namespace LouisAgent.Abstractions.Tools.Scripts;

/// <summary>
/// Runs Python for whoever needs it: the python tools, and the scripts of the skills the agent keeps. It keeps a
/// virtual environment of its own, so installs never touch the system Python or the repository.
/// </summary>
/// <remarks>
/// Shared here because the engine runs skills whether or not a session has the python toolset, and a pack can't be
/// referenced by the engine. What the model calls stays in the pack; only running a script is common.
/// </remarks>
public sealed class PythonRunner
{
    /// <summary>How long one interpreter may take to say its version before the next is asked.</summary>
    internal TimeSpan LookUpLimit { get; init; } = TimeSpan.FromSeconds(15);

    /// <summary>What every Python this starts runs with.</summary>
    public static readonly IReadOnlyDictionary<string, string> PythonEnvironment =
        new Dictionary<string, string>
        {
            ["PYTHONIOENCODING"] = "utf-8",
            ["PYTHONUNBUFFERED"] = "1",
            ["PYTHONDONTWRITEBYTECODE"] = "1",
            ["PIP_DISABLE_PIP_VERSION_CHECK"] = "1",
        };

    /// <summary>
    /// What a Python is asked its version with: on Windows the install manager would install one where there is none.
    /// </summary>
    /// <seealso href="https://docs.python.org/3/using/windows.html#configuration">Python: the install manager's configuration</seealso>
    private static readonly IReadOnlyDictionary<string, string> LookUpEnvironment =
        new Dictionary<string, string> { ["PYTHON_MANAGER_AUTOMATIC_INSTALL"] = "false" };

    private readonly string _workspaceRoot;
    private readonly string _venvDirectory;
    private readonly string? _pythonPath;
    private Interpreter? _baseInterpreter;

    /// <summary>A runner over this workspace, with the interpreter and virtual environment it was given.</summary>
    public PythonRunner(string workspaceRoot, ScriptInterpreters interpreters)
    {
        _workspaceRoot = Path.GetFullPath(workspaceRoot);
        _venvDirectory = Path.GetFullPath(interpreters.PythonVenv ?? UsersVenvDirectory());
        _pythonPath = interpreters.PythonPath;
        Account = interpreters.Account;
    }

    /// <summary>The user every script and probe of this runner runs as.</summary>
    public ChildAccount Account { get; }

    /// <summary>The virtual environment of the user's own, when the host names none.</summary>
    private static string UsersVenvDirectory() =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "louis-agent",
            "python-venv");

    /// <summary>
    /// Runs inline code (written to a temp .py) or an existing script file. Shared with the skills the agent keeps.
    /// Returns null with <paramref name="notInstalled"/> set when no Python 3 is available.
    /// </summary>
    /// <exception cref="OperationCanceledException">The script was stopped through its token.</exception>
    public ProcessRunner.Result? RunScript(
        string? inlineCode,
        string? scriptFile,
        IReadOnlyList<string> arguments,
        string? standardInput,
        TimeSpan timeout,
        out string? notInstalled,
        IReadOnlyDictionary<string, string>? environment = null,
        CancellationToken cancellationToken = default)
    {
        // Asked before the look-up, which starts an interpreter of its own and always finishes.
        cancellationToken.ThrowIfCancellationRequested();
        notInstalled = null;
        if (ResolveInterpreter() is not { } python)
        {
            notInstalled = NotInstalledMessage;
            return null;
        }

        string? tempFile = null;
        if (inlineCode is not null)
        {
            string tempDir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "louis-agent-python")).FullName;
            tempFile = Path.Combine(tempDir, $"snippet_{Guid.NewGuid():N}.py");
            File.WriteAllText(tempFile, inlineCode, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        }

        var env = new Dictionary<string, string>(PythonEnvironment);
        if (environment is not null)
            foreach (var (key, value) in environment)
                env[key] = value;

        try
        {
            var result = ProcessRunner.Run(python.FileName,
                [.. python.PrefixArgs, tempFile ?? scriptFile!, .. arguments],
                WorkingDirectory, timeout, Account, standardInput, env, cancellationToken);
            // Inline snippets run from a temp file; show a stable name in tracebacks instead.
            return tempFile is null ? result : result with { Output = result.Output.Replace(tempFile, "<snippet>") };
        }
        finally
        {
            if (tempFile is not null) TryDelete(tempFile);
        }
    }

    /// <summary>A Python to start, and what goes before the script.</summary>
    public sealed record Interpreter(string FileName, string[] PrefixArgs);

    /// <summary>What to tell the model when there's no Python.</summary>
    public static string NotInstalledMessage => MessageText.Format(RunnerToolMessage.PythonNotInstalled);

    /// <summary>
    /// Where scripts run: the repository Rider's chat is in, which the ACP server sets for the process as each turn
    /// starts, else the workspace. A value of the running process, never a host's setting.
    /// </summary>
    public string WorkingDirectory =>
        Environment.GetEnvironmentVariable("AGENT_WORKING_DIRECTORY") is { Length: > 0 } dir ? dir : _workspaceRoot;

    /// <summary>The virtual environment's Python.</summary>
    public string VenvPython => OperatingSystem.IsWindows()
        ? Path.Combine(_venvDirectory, "Scripts", "python.exe")
        : Path.Combine(_venvDirectory, "bin", "python");

    /// <summary>The venv interpreter once it exists, otherwise the first working Python 3 on this machine.</summary>
    public Interpreter? ResolveInterpreter() =>
        File.Exists(VenvPython) ? new Interpreter(VenvPython, []) : _baseInterpreter ??= FindBaseInterpreter();

    /// <summary>The first Python 3 that starts: the host's, then the machine's.</summary>
    private Interpreter? FindBaseInterpreter()
    {
        var candidates = new List<Interpreter>();
        if (_pythonPath is { } configured) candidates.Add(new(configured, []));
        if (OperatingSystem.IsWindows())
            candidates.AddRange([new("py", ["-3"]), new("python", []), new("python3", [])]);
        else candidates.AddRange([new("python3", []), new("python", [])]);

        // Watched apart from the call: asking a version changes nothing, so one cut off says nothing of the script.
        using var lookUp = EffectOutcome.Watch();

        // Probing with --version also rejects the Windows Store stub, which prints an install hint and exits non-zero.
        return candidates.FirstOrDefault(c =>
        {
            var probe = ProcessRunner.Run(c.FileName, [.. c.PrefixArgs, "--version"], WorkingDirectory, LookUpLimit,
                Account, environment: LookUpEnvironment);
            return probe.ExitCode == 0 && probe.Output.TrimStart().StartsWith("Python 3", StringComparison.Ordinal);
        });
    }

    /// <summary>The virtual environment's folder.</summary>
    public string VenvDirectory => _venvDirectory;

    /// <summary>Looks again next time, once a virtual environment exists.</summary>
    public void ForgetBaseInterpreter() => _baseInterpreter = null;

    /// <summary>Deletes a temporary script, or leaves one that something still holds.</summary>
    private static void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}
