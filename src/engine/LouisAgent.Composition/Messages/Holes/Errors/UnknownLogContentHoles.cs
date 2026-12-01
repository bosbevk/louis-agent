namespace LouisAgent.Composition.Messages.Holes.Errors;

/// <summary>A log-content setting no mode has: the value given, and the modes there are.</summary>
public sealed record UnknownLogContentHoles(string? Value, string Supported);
