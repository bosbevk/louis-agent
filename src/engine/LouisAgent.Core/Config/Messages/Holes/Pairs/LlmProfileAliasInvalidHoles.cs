namespace LouisAgent.Core.Config.Messages.Holes.Pairs;

/// <summary>A profile whose alias is missing or isn't a plain lower-case word.</summary>
public sealed record LlmProfileAliasInvalidHoles(string Name);
