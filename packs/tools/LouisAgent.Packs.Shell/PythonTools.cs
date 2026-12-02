using LouisAgent.Composition.Tools;
using LouisAgent.Composition.Messages;
using System.ComponentModel;
using LouisAgent.Composition.Tools.Scripts;
using System.Text;
using System.Text.RegularExpressions;
using LouisAgent.Composition.Messages.Holes.Files;
using LouisAgent.Composition.Messages.Holes.Processes;
using LouisAgent.Packs.Shell.Messages;
using LouisAgent.Packs.Shell.Messages.Holes;

namespace LouisAgent.Packs.Shell;

/// <summary>
/// Python toolset: run inline code or workspace scripts and manage packages in a dedicated virtual environment,
/// so installs never touch the system Python or the repository.
/// </summary>
public sealed partial class PythonTools
{
    /// <summary>Finds Python, its virtual environment, and runs a script with it in the workspace.</summary>
    private readonly PythonRunner _runner;

    /// <summary>
    /// The Python tools for scripts that run in this workspace, with the host's interpreters, so a package installed
    /// here is there for a skill's script too.
    /// </summary>
    /// <param name="workspaceRoot">Where scripts run.</param>
    /// <param name="interpreters">The interpreters the host runs scripts with.</param>
    public PythonTools(string workspaceRoot, ScriptInterpreters interpreters) =>
        _runner = new PythonRunner(workspaceRoot, interpreters);

    /// <summary>The most a result holds, so a script's output can't flood the context.</summary>
    private const int MaxOutputChars = 12_000;

    /// <summary>The longest a script may be given, in seconds.</summary>
    private const int MostSeconds = 600;

    /// <summary>The most of pip's output a good install hands back.</summary>
    private const int InstalledTail = 1500;

    /// <summary>How long the interpreter's version probe may take.</summary>
    private static readonly TimeSpan ProbeTimeout = TimeSpan.FromSeconds(15);

    /// <summary>How long making the environment or an install may take.</summary>
    private static readonly TimeSpan InstallTimeout = TimeSpan.FromMinutes(5);

    /// <summary>How long listing the environment's packages may take.</summary>
    private static readonly TimeSpan ListTimeout = TimeSpan.FromMinutes(1);

    /// <summary>Runs Python, written here or a .py file in the workspace, in the agent's own environment.</summary>
    [Description("Runs Python code, either inline via 'code' or an existing workspace-relative '.py' file via " +
                 "'scriptPath' — pass exactly one of the two. Uses the agent's own virtual environment once " +
                 "PythonInstallPackages has created one (so installed packages are isolated from the system Python and never " +
                 "touch the repository), otherwise the first Python 3 interpreter found on the machine; it never uses a " +
                 "Windows Store Python stub. Output is capped at 12,000 characters, and the process is killed after " +
                 "timeoutSeconds (default 60, max 600) with its exit code and any traceback included in the result. Use this " +
                 "for data processing, calculations, or anything needing a Python package; for simple file reads/writes " +
                 "prefer the WorkspaceTools file tools, and for shell commands prefer BashRun.")]
    [ToolEffect(Destructive = true, Idempotent = false, OpenWorld = true)]
    public string PythonRun(
        [Description("Inline Python source to run (leave empty when using scriptPath)")]
        string code = "",
        [Description("Workspace-relative path to a .py file to run (leave empty when using code)")]
        string scriptPath = "",
        [Description(
            "Arguments for the script (sys.argv[1:]), space separated; wrap an argument in double quotes to keep spaces")]
        string arguments = "",
        [Description("Text sent to the program's standard input (stdin is closed afterwards)")]
        string standardInput = "",
        [Description("Maximum seconds to run before the process is killed (default 60, max 600)")]
        int timeoutSeconds = 60)
    {
        bool hasCode = !string.IsNullOrWhiteSpace(code);
        bool hasScript = !string.IsNullOrWhiteSpace(scriptPath);
        if (hasCode == hasScript) return MessageText.Format(ShellToolMessage.PassCodeOrScriptPath);

        // A script given by its path must be in the workspace, and be there.
        string? script = null;
        if (hasScript && !TryResolveWorkspacePath(scriptPath, out script, out var error)) return error;
        var missing = new ScriptNotFoundHoles(scriptPath);
        if (hasScript && !File.Exists(script)) return MessageText.Format(ShellToolMessage.ScriptNotFound, missing);

        var result = _runner.RunScript(hasCode ? code : null, script, ProcessRunner.SplitArguments(arguments),
            standardInput,
            TimeSpan.FromSeconds(Math.Clamp(timeoutSeconds, 1, MostSeconds)), out string? notInstalled);
        if (notInstalled is not null) return notInstalled;

        var killed = new ProgramKilledHoles(timeoutSeconds);
        var exited = new ProcessExitCodeHoles(result!.ExitCode);
        var sb = new StringBuilder();
        sb.AppendLine(result.TimedOut
            ? MessageText.Format(ToolMessage.ProgramKilled, killed)
            : MessageText.Format(ToolMessage.ProcessExitCode, exited));
        sb.AppendLine("--- output ---");
        sb.Append(result.Output.Trim());
        return ProcessRunner.Truncate(sb.ToString(), MaxOutputChars);
    }

    /// <summary>Installs packages with pip into the agent's own environment, making it the first time.</summary>
    [Description(
        "Installs one or more packages with pip into the agent's dedicated virtual environment, creating that " +
        "environment on first use so installs never affect the system Python or any other project. Takes " +
        "space-separated pip requirement specifiers only (e.g. 'requests' or 'numpy>=2 pandas==2.2.2') — pip options " +
        "like --index-url or -r requirements.txt are rejected, and each specifier is validated against a strict " +
        "pattern before anything runs. Installation can take up to 5 minutes for large packages; call PythonInfo " +
        "afterward to confirm what actually got installed. Use this before PythonRun needs a package that isn't " +
        "already present — check PythonInfo first if unsure what's installed.")]
    [ToolEffect(Destructive = true, Idempotent = false, OpenWorld = true)]
    public string PythonInstallPackages(
        [Description("Space-separated pip requirement specifiers, e.g. 'requests' or 'numpy>=2 pandas==2.2.2'")]
        string packages)
    {
        var specs = (packages ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (specs.Length == 0) return MessageText.Format(ShellToolMessage.PackagesRequired);
        // Requirement specifiers only — no pip options such as --index-url or -r.
        string? invalid = specs.FirstOrDefault(s => !RequirementSpec().IsMatch(s));
        var refused = new PackageSpecifierInvalidHoles(invalid ?? "");
        if (invalid is not null) return MessageText.Format(ShellToolMessage.PackageSpecifierInvalid, refused);

        if (EnsureVirtualEnvironment() is { } venvError) return venvError;

        var result = ProcessRunner.Run(_runner.VenvPython,
            ["-m", "pip", "install", "--disable-pip-version-check", .. specs],
            _runner.WorkingDirectory, InstallTimeout, environment: PythonRunner.PythonEnvironment);
        var timedOut = new PipTimedOutHoles(ProcessRunner.Tail(result.Output));
        if (result.TimedOut) return MessageText.Format(ShellToolMessage.PipTimedOut, timedOut);

        // pip is chatty; the final lines say what was installed or why it failed.
        var failed = new PipFailedHoles(result.ExitCode, ProcessRunner.Tail(result.Output));
        return result.ExitCode == 0
            ? ProcessRunner.Tail(result.Output, InstalledTail)
            : MessageText.Format(ShellToolMessage.PipFailed, failed);
    }

    /// <summary>Which Python a script runs with, its version, and what the agent's environment holds.</summary>
    [Description("Reports which Python interpreter PythonRun will use, its version, the virtual environment's " +
                 "location, and the full list of packages currently installed in it (via pip list). If the virtual " +
                 "environment hasn't been created yet, says so rather than listing packages. Use this to check whether a " +
                 "package is already available before calling PythonInstallPackages, or to diagnose a PythonRun failure caused " +
                 "by a missing interpreter or package. It makes no changes and runs only version/package-listing probes, not " +
                 "arbitrary commands.")]
    [ToolEffect(Destructive = true, Idempotent = false, OpenWorld = true)]
    public string PythonInfo()
    {
        if (_runner.ResolveInterpreter() is not { } python) return PythonRunner.NotInstalledMessage;

        var version = ProcessRunner.Run(python.FileName, [.. python.PrefixArgs, "--version"], _runner.WorkingDirectory,
            ProbeTimeout);
        var sb = new StringBuilder();
        sb.AppendLine($"Interpreter: {python.FileName} {string.Join(' ', python.PrefixArgs)}".TrimEnd());
        sb.AppendLine($"Version: {version.Output.Trim()}");
        // Whether the agent's own environment is made yet, said beside where it lives.
        var made = File.Exists(_runner.VenvPython) ? ShellToolMessage.VenvCreated : ShellToolMessage.VenvNotCreatedYet;
        sb.AppendLine($"Virtual environment: {_runner.VenvDirectory} ({MessageText.Format(made)})");

        if (File.Exists(_runner.VenvPython))
        {
            var packages = ProcessRunner.Run(_runner.VenvPython,
                ["-m", "pip", "list", "--format=freeze", "--disable-pip-version-check"],
                _runner.WorkingDirectory, ListTimeout, environment: PythonRunner.PythonEnvironment);
            sb.AppendLine("Installed packages:");
            sb.Append(string.IsNullOrWhiteSpace(packages.Output) ? "(none)" : packages.Output.Trim());
        }

        return ProcessRunner.Truncate(sb.ToString().TrimEnd(), MaxOutputChars);
    }

    /// <summary>Makes the agent's own environment the first time it is needed, or says why it couldn't.</summary>
    private string? EnsureVirtualEnvironment()
    {
        if (File.Exists(_runner.VenvPython)) return null;
        if (_runner.ResolveInterpreter() is not { } python) return PythonRunner.NotInstalledMessage;

        Directory.CreateDirectory(Path.GetDirectoryName(_runner.VenvDirectory)!);
        var result = ProcessRunner.Run(python.FileName, [.. python.PrefixArgs, "-m", "venv", _runner.VenvDirectory],
            _runner.WorkingDirectory, InstallTimeout, environment: PythonRunner.PythonEnvironment);
        var notMade = new VenvNotCreatedHoles(_runner.VenvDirectory, ProcessRunner.Tail(result.Output));
        if (result.ExitCode != 0 || !File.Exists(_runner.VenvPython))
            return MessageText.Format(ShellToolMessage.VenvNotCreated, notMade);

        _runner.ForgetBaseInterpreter();
        return null;
    }

    /// <summary>
    /// The full path of a workspace-relative one, or why it is refused when it would leave the workspace.
    /// </summary>
    internal bool TryResolveWorkspacePath(string relativePath, out string fullPath, out string error)
    {
        string root = Path.GetFullPath(_runner.WorkingDirectory);
        fullPath = Path.GetFullPath(Path.Combine(root, relativePath));
        error = "";

        string rootWithSeparator =
            root.EndsWith(Path.DirectorySeparatorChar) ? root : root + Path.DirectorySeparatorChar;
        if (fullPath.Equals(root, StringComparison.OrdinalIgnoreCase) ||
            fullPath.StartsWith(rootWithSeparator, StringComparison.OrdinalIgnoreCase))
            return true;

        var outside = new PathOutsideWorkspaceNamedHoles(relativePath);
        error = MessageText.Format(ToolMessage.PathOutsideWorkspaceNamed, outside);
        return false;
    }

    /// <summary>
    /// A pip requirement specifier and nothing else: a name, its extras and its version constraints, so no pip option
    /// gets through. <c>numpy&gt;=2,&lt;3</c> and <c>uvicorn[standard]</c> match; <c>--index-url</c> doesn't.
    /// </summary>
    [GeneratedRegex(
        """^[A-Za-z0-9][A-Za-z0-9._-]*(\[[A-Za-z0-9._,-]+\])?([<>=!~]=?[A-Za-z0-9.*+!_-]+(,[<>=!~]=?[A-Za-z0-9.*+!_-]+)*)?$""")]
    internal static partial Regex RequirementSpec();
}
