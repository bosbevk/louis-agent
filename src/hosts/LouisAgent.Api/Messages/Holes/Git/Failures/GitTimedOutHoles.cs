namespace LouisAgent.Api.Messages.Holes.Git.Failures;

/// <summary>A git run stopped at the host's wait: that wait, in seconds.</summary>
public sealed record GitTimedOutHoles(int Seconds);
