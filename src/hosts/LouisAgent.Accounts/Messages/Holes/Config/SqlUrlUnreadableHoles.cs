namespace LouisAgent.Accounts.Messages.Holes.Config;

/// <summary>Why the SQL client can't read the accounts' database address.</summary>
public sealed record SqlUrlUnreadableHoles(string Reason);
