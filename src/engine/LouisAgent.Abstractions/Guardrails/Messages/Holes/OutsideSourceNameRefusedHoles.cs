namespace LouisAgent.Abstractions.Guardrails.Messages.Holes;

/// <summary>A source name that was refused, and the longest a name may be.</summary>
public sealed record OutsideSourceNameRefusedHoles(string Name, int MaxLength);
