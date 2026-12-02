namespace LouisAgent.Api.Messages.Holes.Workspace;

/// <summary>A workspace folder that isn't there: the path it was asked for by.</summary>
public sealed record NoFolderHoles(string Path);
