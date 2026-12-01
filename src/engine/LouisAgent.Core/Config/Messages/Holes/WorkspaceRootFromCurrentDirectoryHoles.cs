namespace LouisAgent.Core.Config.Messages.Holes;

/// <summary>The current folder, taken as the workspace when none was given and no repository was found.</summary>
public sealed record WorkspaceRootFromCurrentDirectoryHoles(string Path);
