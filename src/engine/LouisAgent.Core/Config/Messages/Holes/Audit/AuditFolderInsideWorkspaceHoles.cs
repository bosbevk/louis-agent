namespace LouisAgent.Core.Config.Messages.Holes.Audit;

/// <summary>
/// The audit record's folder as it was given and the setting that named it, and the workspace as it was given, each
/// followed by where it leads when a link sends it elsewhere, else nothing.
/// </summary>
public sealed record AuditFolderInsideWorkspaceHoles(
    string Folder,
    string FolderLeadsTo,
    string Setting,
    string Workspace,
    string WorkspaceLeadsTo);
