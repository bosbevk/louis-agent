namespace LouisAgent.Abstractions.Tenancy.Messages.Holes;

/// <summary>The setting whose id is too long, how long that id is, and the longest one there is room for.</summary>
public sealed record ProductLongIdHoles(string Setting, int Length, int Longest);
