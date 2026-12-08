namespace LouisAgent.Orchestrator.Messages.Holes.Repository;

/// <summary>What git said when it couldn't list the programs the service repository's configuration names.</summary>
public sealed record GitConfigUnreadableHoles(string Output);
