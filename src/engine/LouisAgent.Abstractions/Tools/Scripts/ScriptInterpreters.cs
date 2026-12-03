using LouisAgent.Abstractions.Settings;

namespace LouisAgent.Abstractions.Tools.Scripts;

/// <summary>
/// The interpreters every script runs with, a skill's or a shell tool's, so both run the same Python and install
/// into the same virtual environment. Each is found on the machine when none is given; a blank is none.
/// </summary>
public sealed class ScriptInterpreters
{
    /// <summary>The Python 3 to start; none, the first one found on the machine.</summary>
    public string? PythonPath
    {
        get;
        set => field = SettingText.Given(value);
    }

    /// <summary>The virtual environment packages are installed into; none, a folder of the user's own.</summary>
    public string? PythonVenv
    {
        get;
        set => field = SettingText.Given(value);
    }

    /// <summary>The PowerShell to start; none, pwsh, then Windows PowerShell.</summary>
    public string? PowerShellPath
    {
        get;
        set => field = SettingText.Given(value);
    }

    /// <summary>The bash to start; none, /bin/bash, or Git Bash on Windows, never the WSL stub.</summary>
    public string? BashPath
    {
        get;
        set => field = SettingText.Given(value);
    }

    /// <summary>
    /// The user every process the agent starts runs as, one with no write on the skills; none, the host's own.
    /// </summary>
    public string? RunAs
    {
        get;
        set => field = SettingText.Given(value);
    }

    /// <summary>The account a process the agent starts runs under.</summary>
    public ChildAccount Account => new(RunAs);
}
