namespace LouisAgent.Acp.Messages.Holes.Log.GitRoots.Mapped;

/// <summary>How far up from the path the search is, and the folder it checks.</summary>
public sealed record CheckingDepthHoles(int Depth, string Path);
