namespace LouisAgent.Evals.Messages.Holes.Pairs;

/// <summary>A fact about the pair an ask runs on whose words aren't a model, <c>at</c> and an effort.</summary>
public sealed record FactNeedsAPairHoles(string Words, string Kind, string Efforts);
