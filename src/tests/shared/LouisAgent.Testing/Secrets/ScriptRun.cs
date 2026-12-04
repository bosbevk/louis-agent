namespace LouisAgent.Testing.Secrets;

/// <summary>How a script ended: its exit code, and what it wrote to stdout and to stderr.</summary>
public sealed record ScriptRun(int ExitCode, string Output, string Error)
{
    /// <summary>
    /// What it said on stderr as one line: pwsh wraps an error at 80 columns where no console is attached, so a
    /// message is read with its lines joined back.
    /// </summary>
    public string Said =>
        string.Join(' ', Error.Split('\n').Select(line => line.Trim()).Where(line => line.Length > 0));
}
