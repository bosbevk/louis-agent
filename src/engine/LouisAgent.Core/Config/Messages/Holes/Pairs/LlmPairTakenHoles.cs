namespace LouisAgent.Core.Config.Messages.Holes.Pairs;

/// <summary>Two profiles that name the same model word at the same effort.</summary>
public sealed record LlmPairTakenHoles(string First, string Second, string Pair);
