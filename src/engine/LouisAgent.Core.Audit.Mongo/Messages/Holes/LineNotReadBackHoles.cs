namespace LouisAgent.Core.Audit.Mongo.Messages.Holes;

/// <summary>Where the record is kept, the place a lost insert tried, and how long it was looked for there.</summary>
public sealed record LineNotReadBackHoles(string Where, long Sequence, TimeSpan Wait);
