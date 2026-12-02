namespace LouisAgent.Orchestrator.Messages.Holes.BackToMain;

/// <summary>The branch whose uncommitted changes the stash is named for.</summary>
public sealed record StashMessageHoles(string Branch);
