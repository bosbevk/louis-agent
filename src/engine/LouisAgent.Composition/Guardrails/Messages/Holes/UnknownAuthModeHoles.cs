namespace LouisAgent.Composition.Guardrails.Messages.Holes;

/// <summary>An Auth setting no mode has: the value given, and the modes there are.</summary>
public sealed record UnknownAuthModeHoles(string? Value, string Supported);
