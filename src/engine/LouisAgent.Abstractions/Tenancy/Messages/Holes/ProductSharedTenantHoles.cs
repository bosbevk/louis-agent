namespace LouisAgent.Abstractions.Tenancy.Messages.Holes;

/// <summary>A customers' product and an operator's that both name one tenant.</summary>
public sealed record ProductSharedTenantHoles(string Product, string OperatorsProduct, string Tenant);
