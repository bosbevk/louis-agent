namespace LouisAgent.Core.Delegation.Messages.Holes.Sequences.Inputs;

/// <summary>An answer cut to fit a step's input: the most it may hold, the characters kept, and the whole.</summary>
public sealed record SequenceAnswerCutHoles(int Limit, int Kept, int Total);
