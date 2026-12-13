namespace LouisAgent.Core.Delegation.Messages.Holes.Pairs;

/// <summary>The pair asked for, which this host doesn't offer, and the pairs it does, the default marked.</summary>
public sealed record PairNotHereHoles(string Pair, string Pairs);
