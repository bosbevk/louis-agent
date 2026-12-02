namespace LouisAgent.Core.Config.Messages.Holes.Agent.Skills;

/// <summary>The skills' owner's address that isn't an http or https one.</summary>
/// <param name="Address">The address as given.</param>
public sealed record SkillAuthorityNotHttpHoles(string Address);
