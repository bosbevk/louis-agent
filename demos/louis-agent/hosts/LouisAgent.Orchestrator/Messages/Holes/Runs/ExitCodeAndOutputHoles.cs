namespace LouisAgent.Orchestrator.Messages.Holes.Runs;

/// <summary>A run's exit code, a word when it ran out of time, and the end of what it printed.</summary>
public sealed record ExitCodeAndOutputHoles(int ExitCode, string TimedOut, string Output);
