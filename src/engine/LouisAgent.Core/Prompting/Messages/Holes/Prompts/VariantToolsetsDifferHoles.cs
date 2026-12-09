namespace LouisAgent.Core.Prompting.Messages.Holes.Prompts;

/// <summary>A model's file that names other toolsets than the base it stands beside.</summary>
public sealed record VariantToolsetsDifferHoles(string Path, string Base);
