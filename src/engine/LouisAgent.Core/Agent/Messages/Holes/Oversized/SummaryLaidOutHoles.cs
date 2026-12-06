namespace LouisAgent.Core.Agent.Messages.Holes.Oversized;

/// <summary>
/// A summary as the agent reads it: the line on what the tool returned, then its facts, one to a line.
/// </summary>
public sealed record SummaryLaidOutHoles(string Output, string Facts);
