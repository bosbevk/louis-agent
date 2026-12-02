namespace LouisAgent.Core.Prompting.Messages.Holes.Library;

/// <summary>Why the skills' owner couldn't be reached.</summary>
/// <param name="Reason">What the call to it met.</param>
public sealed record SkillsUnreachableHoles(string Reason);
