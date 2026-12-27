namespace LouisAgent.Accounts.Messages.Holes.Store;

/// <summary>How many accounts share an email or a user name with another, and their ids.</summary>
public sealed record AccountsDoubledHoles(int Count, string Ids);
