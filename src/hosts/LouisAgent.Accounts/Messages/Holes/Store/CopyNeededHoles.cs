namespace LouisAgent.Accounts.Messages.Holes.Store;

/// <summary>How many accounts the database holds, and the name of the newest upgrade it waits for.</summary>
public sealed record CopyNeededHoles(int Accounts, string Upgrade);
