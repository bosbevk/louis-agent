namespace LouisAgent.Packs.Git.Messages.Holes;

/// <summary>A git command stopped for taking too long: how long it was given, in seconds.</summary>
public sealed record GitTimeoutHoles(int Seconds);
