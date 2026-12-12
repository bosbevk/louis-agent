namespace LouisAgent.Core.Delegation.Messages.Holes.Pairs;

/// <summary>The agent's address asked without its pair, and the pairs this host offers, the default marked.</summary>
public sealed record AskNeedsPairHoles(string Address, string Pairs);
