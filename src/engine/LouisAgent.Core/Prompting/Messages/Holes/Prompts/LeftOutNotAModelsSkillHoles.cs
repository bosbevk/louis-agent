namespace LouisAgent.Core.Prompting.Messages.Holes.Prompts;

/// <summary>A file that says a skill is left out, though it isn't a model's own file of a skill.</summary>
public sealed record LeftOutNotAModelsSkillHoles(string Path);
