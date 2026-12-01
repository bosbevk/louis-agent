namespace LouisAgent.Core.Config.Messages.Holes.Llm;

/// <summary>A profile with a setting that can't work, and why.</summary>
public sealed record LlmProfileInvalidHoles(string Name, string Reason);
