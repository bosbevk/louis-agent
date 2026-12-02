namespace LouisAgent.Api.Messages.Holes.Git.Changes;

/// <summary>A path the workspace refused: the path, and the workspace's reason.</summary>
public sealed record PathRefusedHoles(string Path, string Reason);
