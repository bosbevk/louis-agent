namespace LouisAgent.Abstractions.Tenancy.Messages.Holes;

/// <summary>A product's tenant setting and the name in it that isn't a plain one.</summary>
public sealed record ProductTenantHoles(string Product, string Setting, string Name);
