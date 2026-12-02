namespace LouisAgent.Abstractions.Messages.Holes.Errors;

/// <summary>A message filled without a value for one of its holes: the message, and the hole left empty.</summary>
public sealed record MessageNeedsValueHoles(string Message, string Hole);
