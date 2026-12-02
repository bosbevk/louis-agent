namespace LouisAgent.Api.Messages.Holes.Workspace;

/// <summary>A workspace file that isn't there: the path it was asked for by.</summary>
public sealed record NoFileHoles(string Path);
