namespace LouisAgent.Accounts.Messages.Holes.Operators;

/// <summary>
/// What was given as the longest a second step, or a recovery code's way back to one, may last, and the range it must
/// be in.
/// </summary>
public sealed record SecondStepMaxAgeHoles(string Given, TimeSpan Shortest, TimeSpan Longest);
