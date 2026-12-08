namespace LouisAgent.Core.Audit.Messages.Holes;

/// <summary>The lock file that couldn't be locked on this OS.</summary>
public sealed record NoFileLockHoles(string Path);
