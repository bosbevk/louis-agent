namespace LouisAgent.Core.Audit.Messages.Holes.Locks;

/// <summary>The record's folder, the lock another writer held, and how long a write waited for it.</summary>
public sealed record AuditLockTimedOutHoles(string Where, string Lock, TimeSpan Wait);
