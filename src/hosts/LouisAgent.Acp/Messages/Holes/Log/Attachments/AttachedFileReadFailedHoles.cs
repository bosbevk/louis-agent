namespace LouisAgent.Acp.Messages.Holes.Log.Attachments;

/// <summary>An attached file that couldn't be read: where it is, and why.</summary>
public sealed record AttachedFileReadFailedHoles(string Path, string Reason);
