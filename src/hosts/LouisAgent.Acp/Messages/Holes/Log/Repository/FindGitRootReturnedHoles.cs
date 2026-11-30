namespace LouisAgent.Acp.Messages.Holes.Log.Repository;

/// <summary>What the search for the git root found, or a word saying it found none.</summary>
public sealed record FindGitRootReturnedHoles(string Root);
