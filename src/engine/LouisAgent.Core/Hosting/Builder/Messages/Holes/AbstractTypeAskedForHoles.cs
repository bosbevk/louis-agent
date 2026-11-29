namespace LouisAgent.Core.Hosting.Builder.Messages.Holes;

/// <summary>What was asked for by an abstract type: a pack or an identity, and the type's name.</summary>
public sealed record AbstractTypeAskedForHoles(string Kind, string Name);
