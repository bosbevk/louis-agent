namespace LouisAgent.Acp.Messages.Holes.Log.Attachments;

/// <summary>An attached file read: its name, where it was read from, and how long it is.</summary>
public sealed record AttachedFileReadHoles(string Name, string Path, int Chars);
