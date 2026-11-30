namespace LouisAgent.Packs.Calculator.Messages.Holes;

/// <summary>The most sums one call may hold, and how many this one had.</summary>
public sealed record TooManySumsHoles(int Most, int Count);
