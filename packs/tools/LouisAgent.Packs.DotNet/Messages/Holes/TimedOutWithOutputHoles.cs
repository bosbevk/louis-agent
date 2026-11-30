namespace LouisAgent.Packs.DotNet.Messages.Holes;

/// <summary>The last of what a command printed before it ran out of time.</summary>
public sealed record TimedOutWithOutputHoles(string Output);
