namespace LouisAgent.Abstractions.Tenancy.Messages.Holes;

/// <summary>A product and an entry of its addresses that isn't a host name.</summary>
public sealed record ProductHostHoles(string Product, string Host);
