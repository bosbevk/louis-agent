namespace LouisAgent.Orchestrator.Messages.Holes.BackToMain;

/// <summary>The branch whose changes couldn't be stashed, and what git said.</summary>
public sealed record StashFailedHoles(string Branch, string Output);
