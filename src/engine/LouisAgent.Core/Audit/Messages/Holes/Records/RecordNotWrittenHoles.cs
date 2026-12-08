namespace LouisAgent.Core.Audit.Messages.Holes.Records;

/// <summary>The tool whose record couldn't be made into a line, and why.</summary>
public sealed record RecordNotWrittenHoles(string Tool, string Reason);
