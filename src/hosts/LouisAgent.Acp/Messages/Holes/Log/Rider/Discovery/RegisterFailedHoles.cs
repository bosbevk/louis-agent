namespace LouisAgent.Acp.Messages.Holes.Log.Rider.Discovery;

/// <summary>A tool the engine refused, and why.</summary>
public sealed record RegisterFailedHoles(string Name, string Reason);
