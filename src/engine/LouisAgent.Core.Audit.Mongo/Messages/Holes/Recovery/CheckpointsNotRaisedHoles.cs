namespace LouisAgent.Core.Audit.Mongo.Messages.Holes.Recovery;

/// <summary>Where the record is kept, and how long recovery may raise the gone writers' checkpoints.</summary>
public sealed record CheckpointsNotRaisedHoles(string Where, TimeSpan Wait);
