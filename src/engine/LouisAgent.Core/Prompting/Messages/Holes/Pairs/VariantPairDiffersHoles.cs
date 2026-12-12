namespace LouisAgent.Core.Prompting.Messages.Holes.Pairs;

/// <summary>A model's voice that names another model and effort than the base it stands beside.</summary>
public sealed record VariantPairDiffersHoles(string Path, string Base);
