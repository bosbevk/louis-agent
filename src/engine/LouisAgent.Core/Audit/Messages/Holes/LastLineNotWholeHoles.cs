namespace LouisAgent.Core.Audit.Messages.Holes;

/// <summary>The audit file whose last line is torn or not an audit line.</summary>
public sealed record LastLineNotWholeHoles(string File);
