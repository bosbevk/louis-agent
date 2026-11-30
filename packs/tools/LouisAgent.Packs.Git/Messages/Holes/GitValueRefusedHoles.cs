namespace LouisAgent.Packs.Git.Messages.Holes;

/// <summary>The parameter whose value starts with a dash, and the value git would have read as an option.</summary>
public sealed record GitValueRefusedHoles(string Parameter, string Value);
