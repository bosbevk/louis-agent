namespace LouisAgent.Core.Hosting.Messages.Holes.Audit;

/// <summary>Where a database store keeps the record, as the store names it: the server, database and collection.</summary>
public sealed record AuditRecordInDatabaseHoles(string Where);
