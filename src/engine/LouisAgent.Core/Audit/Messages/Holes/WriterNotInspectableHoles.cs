namespace LouisAgent.Core.Audit.Messages.Holes;

/// <summary>The start recovery couldn't decide on, and the lock file of its writer it couldn't look at.</summary>
public sealed record WriterNotInspectableHoles(string Operation, string LockFile);
