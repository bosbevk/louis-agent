namespace LouisAgent.Api.Evals.Messages.Holes.Pairs;

/// <summary>The pair asked for, and the pairs the host has with its own marked.</summary>
public sealed record PairNotHereHoles(string Pair, string Available);
