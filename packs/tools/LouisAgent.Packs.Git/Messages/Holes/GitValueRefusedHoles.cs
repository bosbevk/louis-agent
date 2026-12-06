namespace LouisAgent.Packs.Git.Messages.Holes;

/// <summary>The parameter whose value was refused before git ran, and that value.</summary>
public sealed record GitValueRefusedHoles(string Parameter, string Value);
