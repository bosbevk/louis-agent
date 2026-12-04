namespace LouisAgent.Testing.Secrets;

/// <summary>How a script ended: its exit code, and what it wrote to stdout and to stderr.</summary>
public sealed record ScriptRun(int ExitCode, string Output, string Error);
