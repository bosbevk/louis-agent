namespace LouisAgent.Accounts.Messages.Holes.Operators;

/// <summary>What was given as the longest a second step may last, and the range it must be in.</summary>
public sealed record SecondStepMaxAgeHoles(string Given, TimeSpan Shortest, TimeSpan Longest);
