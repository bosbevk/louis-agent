namespace LouisAgent.Acp.Messages.Holes.Log.Rider.Discovery;

/// <summary>How many of Rider's tools took, out of how many it listed.</summary>
public sealed record RegisteredHoles(int Registered, int Count);
