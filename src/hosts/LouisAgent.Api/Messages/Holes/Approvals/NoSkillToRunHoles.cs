namespace LouisAgent.Api.Messages.Holes.Approvals;

/// <summary>The skill a host asked to run that has no version it may run.</summary>
/// <param name="Name">The skill's name.</param>
public sealed record NoSkillToRunHoles(string Name);
