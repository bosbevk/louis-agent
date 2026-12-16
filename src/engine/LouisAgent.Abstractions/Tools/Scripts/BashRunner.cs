using System.Text;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Abstractions.Tools.Scripts.Messages;

namespace LouisAgent.Abstractions.Tools.Scripts;

/// <summary>
/// Runs bash for whoever needs it: the bash tools, and the scripts of the skills the agent keeps. Git Bash on Windows,
/// /bin/bash elsewhere, and never the WSL stub.
/// </summary>
/// <remarks>
/// Shared here because the engine runs skills whether or not a session has the toolset, and a pack can't be referenced
/// by the engine. What the model calls stays in the pack; only running a script is common.
/// </remarks>
public sealed class BashRunner
{
    private readonly string _workspaceRoot;
    private readonly string? _bashPath;

    /// <summary>A runner over this workspace, with the bash the host was given.</summary>
    public BashRunner(string workspaceRoot, ScriptInterpreters interpreters)
    {
        _workspaceRoot = Path.GetFullPath(workspaceRoot);
        _bashPath = interpreters.BashPath;
        Account = interpreters.Account;
    }

    /// <summary>The user every script and probe of this runner runs as.</summary>
    public ChildAccount Account { get; }

    /// <summary>
    /// Runs inline script text (written to a temp .sh with LF endings) or an existing script file.
    /// Returns null with <paramref name="notInstalled"/> set when no usable bash exists.
    /// </summary>
    /// <exception cref="OperationCanceledException">The script was stopped through its token.</exception>
    public ProcessRunner.Result? RunScript(
        string? inlineScript,
        string? scriptFile,
        IReadOnlyList<string> arguments,
        string? standardInput,
        TimeSpan timeout,
        bool strict,
        out string? notInstalled,
        IReadOnlyDictionary<string, string>? environment = null,
        CancellationToken cancellationToken = default)
    {
        notInstalled = null;
        if (FindBash(_bashPath) is not { } bash)
        {
            notInstalled = NotInstalledMessage;
            return null;
        }

        string? tempFile = null;
        if (inlineScript is not null)
        {
            string tempDir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "louis-agent-bash")).FullName;
            tempFile = Path.Combine(tempDir, $"script_{Guid.NewGuid():N}.sh");
            File.WriteAllText(tempFile, inlineScript.Replace("\r\n", "\n"),
                new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        }

        try
        {
            // Strict mode via options rather than a prepended line, so error line numbers match the script.
            string[] options = strict ? ["-o", "errexit", "-o", "nounset", "-o", "pipefail"] : [];
            // Forward slashes: Git Bash accepts C:/... paths reliably.
            string target = (tempFile ?? scriptFile!).Replace('\\', '/');

            // Script arguments travel in environment variables and the launcher rebuilds "$@" from them: Git Bash
            // re-parses its Windows command line (quotes, globs), so argv would not arrive verbatim.
            var env = new Dictionary<string, string>(environment ?? new Dictionary<string, string>())
            {
                ["LOUIS_AGENT_ARGC"] = arguments.Count.ToString(System.Globalization.CultureInfo.InvariantCulture),
            };
            for (int i = 0; i < arguments.Count; i++) env[$"LOUIS_AGENT_ARG_{i}"] = arguments[i];

            var result = ProcessRunner.Run(bash, [.. options, "-c", Launcher, target], WorkingDirectory, timeout,
                Account, standardInput, env, cancellationToken);
            return tempFile is null ? result : result with { Output = result.Output.Replace(target, "<script>") };
        }
        finally
        {
            if (tempFile is not null)
            {
                try
                {
                    File.Delete(tempFile);
                }
                catch (IOException)
                {
                }
                catch (UnauthorizedAccessException)
                {
                }
            }
        }
    }

    /// <summary>
    /// What bash runs: it rebuilds the arguments from their variables, then sources the script, which is <c>$0</c>, so
    /// errors keep the script's own file name and line numbers.
    /// </summary>
    private const string Launcher =
        """
        __a=(); for ((__i = 0; __i < LOUIS_AGENT_ARGC; __i++)); do __v="LOUIS_AGENT_ARG_$__i"; __a+=("${!__v}"); done; unset __i __v; source "$0" "${__a[@]+"${__a[@]}"}"
        """;

    /// <summary>What to tell the model when there's no bash.</summary>
    public static string NotInstalledMessage => MessageText.Format(RunnerToolMessage.BashNotInstalled);

    /// <summary>The bash this machine has, looked for once per process.</summary>
    private static readonly Lazy<string?> MachinesBash = new(FindMachinesBash);

    /// <summary>
    /// The bash to start: the one the host names when it is there, else the machine's. Never the WSL stub in System32,
    /// which starts a separate Linux environment and drops the process environment.
    /// </summary>
    public static string? FindBash(string? named) =>
        named is not null && File.Exists(named) ? named : MachinesBash.Value;

    /// <summary>/bin/bash or /usr/bin/bash, or Git Bash on Windows, the first that is there.</summary>
    private static string? FindMachinesBash()
    {
        if (!OperatingSystem.IsWindows())
            return new[] { "/bin/bash", "/usr/bin/bash" }.FirstOrDefault(File.Exists);

        string[] roots =
        [
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs"),
        ];
        var gitBash = roots.Where(r => r.Length > 0).Select(r => Path.Combine(r, "Git", "bin", "bash.exe"))
            .FirstOrDefault(File.Exists);
        return gitBash ?? FindGitBashNextToGitOnPath();
    }

    /// <summary>Git Bash beside a git on the PATH: git.exe is in Git\cmd or Git\bin, bash.exe in Git\bin.</summary>
    /// <remarks>PATH is the process's own, set by the machine, never a setting of the host's.</remarks>
    private static string? FindGitBashNextToGitOnPath() =>
        (Environment.GetEnvironmentVariable("PATH") ?? "")
        .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
        .Where(dir => File.Exists(Path.Combine(dir, "git.exe")))
        .Select(dir => Path.GetFullPath(Path.Combine(dir, "..", "bin", "bash.exe")))
        .FirstOrDefault(File.Exists);

    /// <summary>
    /// Where scripts run: the repository Rider's chat is in, which the ACP server sets for the process as each turn
    /// starts, else the workspace. A value of the running process, never a host's setting.
    /// </summary>
    public string WorkingDirectory =>
        Environment.GetEnvironmentVariable("AGENT_WORKING_DIRECTORY") is { Length: > 0 } dir ? dir : _workspaceRoot;
}
