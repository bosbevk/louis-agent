namespace LouisAgent.Core.Delegation.Messages.Holes.Sequences.Inputs;

/// <summary>The oldest answers left out of a step's input: the most it may hold, and how many went.</summary>
public sealed record SequenceAnswersLeftOutHoles(int Limit, int Count);
