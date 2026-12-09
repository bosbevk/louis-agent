namespace LouisAgent.Core.Prompting.Messages.Holes.Prompts;

/// <summary>A model's file whose level isn't its base's, and the base it stands in for.</summary>
public sealed record VariantLevelDiffersHoles(string Path, string Base);
