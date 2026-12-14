namespace LouisAgent.AuditCheck.Messages.Holes.Writers;

/// <summary>A writer that kept its record in a database, its lines and the system it claimed to run on.</summary>
public sealed record WriterInDatabaseHoles(string Writer, long Lines, string Os);
