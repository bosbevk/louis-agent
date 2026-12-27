namespace LouisAgent.Accounts.Messages.Holes.Store;

/// <summary>A tenant that has no product, and how many people are in it.</summary>
public sealed record TenantWithoutProductHoles(string Tenant, int Members);
