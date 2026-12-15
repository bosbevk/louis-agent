namespace LouisAgent.Core.Audit.Mongo.Messages.Holes.Settings;

/// <summary>The lease the setting names, and the shortest and the longest a writer's lease may be.</summary>
public sealed record WriterLeaseOutOfRangeHoles(TimeSpan Lease, TimeSpan Shortest, TimeSpan Longest);
