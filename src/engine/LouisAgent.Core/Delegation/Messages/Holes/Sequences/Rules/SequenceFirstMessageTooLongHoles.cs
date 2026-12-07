namespace LouisAgent.Core.Delegation.Messages.Holes.Sequences.Rules;

/// <summary>A first message too long for a step: the sequence, its length, and the most a step may hold.</summary>
public sealed record SequenceFirstMessageTooLongHoles(string Sequence, int Length, int Limit);
