namespace LouisAgent.Acp.Messages.Holes.Log.GitRoots.Direct;

/// <summary>The working path, with its slashes made one kind, that a repository is looked for from.</summary>
public sealed record FindGitRootNormalizedHoles(string Path);
