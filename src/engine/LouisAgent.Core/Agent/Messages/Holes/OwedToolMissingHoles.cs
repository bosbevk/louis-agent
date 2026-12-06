namespace LouisAgent.Core.Agent.Messages.Holes;

/// <summary>The tool an answer never called, and how often the model was asked for it.</summary>
public sealed record OwedToolMissingHoles(string Tool, int Asks);
