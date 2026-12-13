namespace LouisAgent.Core.Delegation.Messages.Holes.Pairs;

/// <summary>An agent, by its address, and the one pair it runs on.</summary>
public sealed record AgentPairHoles(string Address, string Pair);
