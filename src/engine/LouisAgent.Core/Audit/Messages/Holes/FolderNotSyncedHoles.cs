namespace LouisAgent.Core.Audit.Messages.Holes;

/// <summary>The folder that couldn't be synced, and the error the OS gave.</summary>
public sealed record FolderNotSyncedHoles(string Folder, int Code);
