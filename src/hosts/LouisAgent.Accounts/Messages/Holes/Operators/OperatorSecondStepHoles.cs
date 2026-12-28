namespace LouisAgent.Accounts.Messages.Holes.Operators;

/// <summary>Which operator's account it was, by its id, and what was done to its second step.</summary>
public sealed record OperatorSecondStepHoles(string Account, string Change);
