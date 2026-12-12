namespace LouisAgent.Core.Delegation.Messages.Holes.Pairs;

/// <summary>The pair a visitor's turn asked for, off the default, and the host's pairs, the default marked.</summary>
public sealed record PairNotForVisitorsHoles(string Pair, string Pairs);
