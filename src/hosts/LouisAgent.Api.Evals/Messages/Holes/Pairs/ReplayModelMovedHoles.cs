namespace LouisAgent.Api.Evals.Messages.Holes.Pairs;

/// <summary>The pair, the model the run recorded for it and the model it resolves to now.</summary>
public sealed record ReplayModelMovedHoles(string Pair, string Recorded, string Now);
