namespace LouisAgent.Evals.Messages.Holes.Pairs;

/// <summary>The pair an ask's agent ran on, and the pair the <c>asked-on</c> fact wanted instead.</summary>
public sealed record AskRanOnAnotherPairHoles(string Ran, string Pair);
