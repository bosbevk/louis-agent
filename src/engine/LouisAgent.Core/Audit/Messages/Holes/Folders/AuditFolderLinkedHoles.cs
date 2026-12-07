namespace LouisAgent.Core.Audit.Messages.Holes.Folders;

/// <summary>The folder the record was to be kept in, and the link on the way to it.</summary>
public sealed record AuditFolderLinkedHoles(string Folder, string Link);
