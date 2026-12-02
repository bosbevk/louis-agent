
using LouisAgent.Packs.Shell.Messages.Holes;
using System.ComponentModel;
using LouisAgent.Abstractions.Messages;

namespace LouisAgent.Packs.Shell.Messages;

/// <summary>
/// What the shell toolset tells the model: what went wrong and what to do instead. Each member is named for what
/// happened, its <c>[Description]</c> is the text, and its named holes are the record it names, filled by
/// <c>MessageText.Format</c>.
/// </summary>
public enum ShellToolMessage
{
    [Description("Error: pass exactly one of 'script' or 'scriptPath'.")]
    PassScriptOrScriptPath,

    [Description("Error: pass exactly one of 'code' or 'scriptPath'.")]
    PassCodeOrScriptPath,

    [Description("Error: script '{Path}' not found.")]
    [Holes(typeof(ScriptNotFoundHoles))]
    ScriptNotFound,

    [Description("Error: scriptPath must be a .ps1 file.")]
    ScriptPathNotPs1,

    [Description("Error: specify at least one package.")]
    PackagesRequired,

    [Description("Error: '{Specifier}' is not a valid package specifier.")]
    [Holes(typeof(PackageSpecifierInvalidHoles))]
    PackageSpecifierInvalid,

    [Description(
        "Error: could not create the virtual environment at {Directory} (on Debian/Ubuntu install the 'python3-venv' package).\n{Output}")]
    [Holes(typeof(VenvNotCreatedHoles))]
    VenvNotCreated,

    [Description("Script was still running after {Seconds}s and was killed.")]
    [Holes(typeof(ScriptKilledHoles))]
    ScriptKilled,

    [Description("\nHint: the script has Windows (CRLF) line endings; convert it to LF.")]
    BashCrlfHint,

    [Description("pip install timed out.\n{Output}")]
    [Holes(typeof(PipTimedOutHoles))]
    PipTimedOut,

    [Description("pip install FAILED (exit code {ExitCode}).\n{Output}")]
    [Holes(typeof(PipFailedHoles))]
    PipFailed,

    [Description("created")] VenvCreated,

    [Description("not created yet; PythonInstallPackages creates it")]
    VenvNotCreatedYet,
}
