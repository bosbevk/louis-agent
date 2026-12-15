namespace LouisAgent.Core.Audit.Mongo.Messages.Holes.Recovery;

/// <summary>Where the record is kept, and how long recovery may read the other writers and their lines.</summary>
public sealed record RecoveryTimedOutHoles(string Where, TimeSpan Wait);
