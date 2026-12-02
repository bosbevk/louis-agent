namespace LouisAgent.Orchestrator.Messages.Holes.Repository;

/// <summary>The main branch whose tip the fix's branch must start from.</summary>
public sealed record CheckBranchFromMainTipHoles(string Branch);
