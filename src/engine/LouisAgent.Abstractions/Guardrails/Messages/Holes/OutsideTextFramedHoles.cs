namespace LouisAgent.Abstractions.Guardrails.Messages.Holes;

/// <summary>A framed outside text: its source's kind and name, the boundary both lines carry, and the text.</summary>
public sealed record OutsideTextFramedHoles(string Kind, string Name, string Boundary, string Text);
