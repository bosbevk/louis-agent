namespace LouisAgent.Core.Agent.Messages.Holes.Audit;

/// <summary>The tool whose call the record took no line for, and what the record said.</summary>
public sealed record CallNotRecordedHoles(string Tool, string Reason);
