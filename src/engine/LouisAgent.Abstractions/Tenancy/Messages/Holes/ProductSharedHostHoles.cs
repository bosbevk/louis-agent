namespace LouisAgent.Abstractions.Tenancy.Messages.Holes;

/// <summary>The two products that both name one address.</summary>
public sealed record ProductSharedHostHoles(string Product, string Other, string Host);
