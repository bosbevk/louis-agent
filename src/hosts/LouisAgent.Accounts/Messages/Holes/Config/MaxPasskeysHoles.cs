namespace LouisAgent.Accounts.Messages.Holes.Config;

/// <summary>What was given as the most passkeys an account may have, and the range it must be in.</summary>
public sealed record MaxPasskeysHoles(string Given, int Lowest, int Highest);
