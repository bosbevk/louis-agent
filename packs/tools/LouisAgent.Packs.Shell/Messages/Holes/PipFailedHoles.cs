namespace LouisAgent.Packs.Shell.Messages.Holes;

/// <summary>The exit code pip failed with, and the last of what it printed.</summary>
public sealed record PipFailedHoles(int ExitCode, string Output);
