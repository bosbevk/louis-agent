namespace LouisAgent.Packs.Shell.Messages.Holes;

/// <summary>The last of what pip printed before it ran out of time.</summary>
public sealed record PipTimedOutHoles(string Output);
