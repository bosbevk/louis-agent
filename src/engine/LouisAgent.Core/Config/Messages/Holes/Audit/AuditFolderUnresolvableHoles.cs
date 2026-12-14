namespace LouisAgent.Core.Config.Messages.Holes.Audit;

/// <summary>The folder that couldn't be followed to where it leads, and what the file system said.</summary>
public sealed record AuditFolderUnresolvableHoles(string Folder, string Error);
