namespace LouisAgent.Core.Messages.Holes.Commands;

/// <summary>The word as it was typed, and the command it looks like.</summary>
public sealed record MistypedCommandHoles(string Typed, string Nearest);
