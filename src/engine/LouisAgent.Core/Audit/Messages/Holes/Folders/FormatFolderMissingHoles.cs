namespace LouisAgent.Core.Audit.Messages.Holes.Folders;

/// <summary>The audit folder with no folder of this format, and the format's folder's name.</summary>
public sealed record FormatFolderMissingHoles(string Audit, string Format);
