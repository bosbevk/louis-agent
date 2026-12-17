using System.Text;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Abstractions.Tools.Outcomes;
using LouisAgent.Abstractions.Tools.Scripts.Messages;

namespace LouisAgent.Abstractions.Tools.Scripts;

/// <summary>
/// Runs PowerShell for whoever needs it: the powershell tools, and the scripts of the skills the agent keeps.
/// It starts PowerShell 7 or, on Windows, 5.1, without profiles or prompts and with UTF-8 output.
/// </summary>
/// <remarks>
/// Shared here because the engine runs skills whether or not a session has the toolset, and a pack can't be referenced
/// by the engine. What the model calls stays in the pack; only running a script is common.
/// </remarks>
public sealed class PowerShellRunner
{
    /// <summary>How long one PowerShell may take to say its version before the next is asked.</summary>
    internal TimeSpan LookUpLimit { get; init; } = TimeSpan.FromSeconds(20);

    // UTF-8 with BOM: Windows PowerShell 5.1 reads BOM-less scripts as ANSI and mangles non-ASCII text.
    private static readonly UTF8Encoding ScriptEncoding = new(encoderShouldEmitUTF8Identifier: true);

    // Runs the target script with UTF-8 output (5.1 otherwise writes redirected output in the OEM code page)
    // and propagates its exit code: an explicit 'exit n' wins, an uncaught error gives 1.
    private const string WrapperScript = """
                                         [Console]::OutputEncoding = [System.Text.UTF8Encoding]::new($false)
                                         $OutputEncoding = [System.Text.UTF8Encoding]::new($false)
                                         $target = $args[0]
                                         $rest = @($args | Select-Object -Skip 1)
                                         $global:LASTEXITCODE = 0
                                         try { & $target @rest } catch { [Console]::Error.WriteLine(($_ | Out-String).Trim()); exit 1 }
                                         exit $LASTEXITCODE
                                         """;

    private readonly string _workspaceRoot;
    private readonly string? _powerShellPath;
    private Interpreter? _interpreter;

    /// <summary>A runner over this workspace, with the PowerShell the host was given.</summary>
    public PowerShellRunner(string workspaceRoot, ScriptInterpreters interpreters)
    {
        _workspaceRoot = Path.GetFullPath(workspaceRoot);
        _powerShellPath = interpreters.PowerShellPath;
        Account = interpreters.Account;
    }

    /// <summary>The user every script and probe of this runner runs as.</summary>
    public ChildAccount Account { get; }

    /// <summary>
    /// Runs inline script text (written to a temp .ps1) or an existing .ps1 file through the UTF-8 wrapper.
    /// Shared with the skills the agent keeps. Returns null with <paramref name="notInstalled"/> set when no
    /// PowerShell is available.
    /// </summary>
    /// <exception cref="OperationCanceledException">The script was stopped through its token.</exception>
    public ProcessRunner.Result? RunScript(
        string? inlineScript,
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
        if (ResolveInterpreter() is not { } shell)
        {
            notInstalled = NotInstalledMessage;
            return null;
        }

        string tempDir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "louis-agent-powershell")).FullName;
        string id = Guid.NewGuid().ToString("N");
        string wrapper = Path.Combine(tempDir, $"wrapper_{id}.ps1");
        string? tempScript = inlineScript is null ? null : Path.Combine(tempDir, $"script_{id}.ps1");

        try
        {
            File.WriteAllText(wrapper, WrapperScript, ScriptEncoding);
            if (tempScript is not null) File.WriteAllText(tempScript, inlineScript, ScriptEncoding);

            var result = ProcessRunner.Run(shell.FileName,
                [.. shell.BaseArgs, "-File", wrapper, tempScript ?? scriptFile!, .. arguments],
                WorkingDirectory, timeout, Account, standardInput, environment, cancellationToken);

            // Show a stable name instead of the temp path in error positions.
            return tempScript is null ? result : result with { Output = result.Output.Replace(tempScript, "<script>") };
        }
        finally
        {
            TryDelete(wrapper);
            if (tempScript is not null) TryDelete(tempScript);
        }
    }

    /// <summary>A PowerShell to start, and its fixed arguments.</summary>
    public sealed record Interpreter(string FileName, string[] BaseArgs);

    /// <summary>What to tell the model when there's no PowerShell.</summary>
    public static string NotInstalledMessage => MessageText.Format(RunnerToolMessage.PowerShellNotInstalled);

    /// <summary>
    /// Where scripts run: the repository Rider's chat is in, which the ACP server sets for the process as each turn
    /// starts, else the workspace. A value of the running process, never a host's setting.
    /// </summary>
    public string WorkingDirectory =>
        Environment.GetEnvironmentVariable("AGENT_WORKING_DIRECTORY") is { Length: > 0 } dir ? dir : _workspaceRoot;

    /// <summary>The PowerShell scripts run with, looked for once.</summary>
    public Interpreter? ResolveInterpreter() => _interpreter ??= FindInterpreter();

    /// <summary>The first PowerShell that starts: the host's, then pwsh, then Windows PowerShell.</summary>
    private Interpreter? FindInterpreter()
    {
        var candidates = new List<string>();
        if (_powerShellPath is { } configured) candidates.Add(configured);
        candidates.Add("pwsh");
        if (OperatingSystem.IsWindows()) candidates.Add("powershell.exe");

        // Watched apart from the call: asking a version changes nothing, so one cut off says nothing of the script.
        using var lookUp = EffectOutcome.Watch();
        foreach (string candidate in candidates)
        {
            // ExecutionPolicy only exists on Windows; elsewhere scripts are always allowed.
            string[] baseArgs = OperatingSystem.IsWindows()
                ? ["-NoProfile", "-NonInteractive", "-ExecutionPolicy", "Bypass"]
                : ["-NoProfile", "-NonInteractive"];
            var probe = ProcessRunner.Run(candidate, [.. baseArgs, "-Command", "$PSVersionTable.PSVersion.Major"],
                WorkingDirectory, LookUpLimit, Account);
            if (probe.ExitCode == 0 && int.TryParse(probe.Output.Trim(), out _))
                return new Interpreter(candidate, baseArgs);
        }

        return null;
    }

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
