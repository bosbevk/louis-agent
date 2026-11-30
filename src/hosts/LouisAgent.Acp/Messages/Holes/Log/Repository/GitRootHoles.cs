namespace LouisAgent.Acp.Messages.Holes.Log.Repository;

/// <summary>The root of the git repository the active file is in, which the turn's tools work in.</summary>
public sealed record GitRootHoles(string Root);
