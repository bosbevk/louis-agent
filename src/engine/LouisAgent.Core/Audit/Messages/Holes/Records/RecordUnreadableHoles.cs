namespace LouisAgent.Core.Audit.Messages.Holes.Records;

/// <summary>The file and the line whose record doesn't read, and why.</summary>
public sealed record RecordUnreadableHoles(string File, long Line, string Reason);
