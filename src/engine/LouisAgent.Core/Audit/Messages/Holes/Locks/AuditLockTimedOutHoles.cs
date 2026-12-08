namespace LouisAgent.Core.Audit.Messages.Holes.Locks;

/// <summary>The record's folder, the full path of the lock another writer held, and how long a write waited.</summary>
public sealed record AuditLockTimedOutHoles(string Where, string Lock, TimeSpan Wait);
