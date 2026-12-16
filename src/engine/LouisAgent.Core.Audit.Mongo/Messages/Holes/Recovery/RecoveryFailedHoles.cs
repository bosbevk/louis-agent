namespace LouisAgent.Core.Audit.Mongo.Messages.Holes.Recovery;

/// <summary>Where the record is kept, and why the driver says recovery's work on the database failed.</summary>
public sealed record RecoveryFailedHoles(string Where, string Reason);
