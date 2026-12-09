namespace LouisAgent.Core.Prompting.Messages.Holes.Prompts;

/// <summary>A model's prompt file with no base file beside it, and the base it needs.</summary>
public sealed record VariantWithoutBaseHoles(string Path, string Base);
