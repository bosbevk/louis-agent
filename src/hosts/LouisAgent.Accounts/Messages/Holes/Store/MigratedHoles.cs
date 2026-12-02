namespace LouisAgent.Accounts.Messages.Holes.Store;

/// <summary>How many migrations the start applied, and the tenant every account falls under.</summary>
public sealed record MigratedHoles(int Applied, string Tenant);
