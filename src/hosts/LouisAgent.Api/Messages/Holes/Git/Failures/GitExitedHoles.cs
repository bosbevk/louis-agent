namespace LouisAgent.Api.Messages.Holes.Git.Failures;

/// <summary>A git run that failed and said nothing: the code it exited with.</summary>
public sealed record GitExitedHoles(int ExitCode);
